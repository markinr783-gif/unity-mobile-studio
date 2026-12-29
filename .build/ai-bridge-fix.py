from pathlib import Path

root = Path("UnityMobileStudio/app/src/main")
main_path = root / "java/com/unitymobilestudio/MainActivity.kt"
store_path = root / "java/com/unitymobilestudio/engine/SceneStore.kt"
bridge_path = root / "java/com/unitymobilestudio/engine/GitHubDeveloperBridge.kt"
manifest_path = root / "AndroidManifest.xml"
gradle_path = root.parent.parent / "build.gradle.kts"

bridge_source = r"""
package com.unitymobilestudio.engine

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import org.json.JSONObject
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

object GitHubDeveloperBridge {
    data class Config(val repository: String, val token: String, val branch: String = "main")
    private const val API = "https://api.github.com"
    private const val PREFS = "ums_ai_developer_bridge"
    private const val KEY_ALIAS = "ums_ai_bridge_token_key"
    private const val COMMAND_PATH = ".ai-bridge/command.json"
    private const val STATE_PATH = ".ai-bridge/device-state.json"

    fun loadConfig(context: Context): Config? = runCatching {
        val prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        val repository = prefs.getString("repository", null) ?: return@runCatching null
        val encrypted = prefs.getString("token", null) ?: return@runCatching null
        val token = decrypt(encrypted)
        if (token.isBlank()) return@runCatching null
        Config(repository, token, prefs.getString("branch", "main") ?: "main")
    }.getOrNull()

    fun saveConfig(context: Context, config: Config) {
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit()
            .putString("repository", config.repository)
            .putString("branch", config.branch)
            .putString("token", encrypt(config.token))
            .apply()
    }

    fun disconnect(context: Context) {
        context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit()
            .remove("repository").remove("branch").remove("token")
            .remove("last_command_sha").apply()
    }

    fun initialize(context: Context, config: Config) {
        require(config.repository.matches(Regex("^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))) {
            "Проверка формата: укажи owner/name"
        }
        var stage = "1/4a: проверка действительности токена через GitHub"
        var authenticatedLogin = "не определён"
        try {
            val authenticatedUser = requestJson(API + "/user", "GET", config.token)
            authenticatedLogin = authenticatedUser.optString("login", "не определён")
            stage = "1/4b: проверка доступа аккаунта @" + authenticatedLogin + " к репозиторию"
            val repositoryInfo = requestJson(API + "/repos/" + config.repository, "GET", config.token)
            require(repositoryInfo.optBoolean("private")) {
                "Репозиторий найден, но он не приватный."
            }
            stage = "2/4: чтение .ai-bridge/command.json"
            val commandUrl = API + "/repos/" + config.repository + "/contents/" + COMMAND_PATH
            val commandFile = try {
                requestJson(commandUrl + "?ref=" + config.branch, "GET", config.token)
            } catch (error: Exception) {
                if (error.message?.contains("404") != true) throw error
                stage = "3/4: создание .ai-bridge/command.json (нужен Contents: Read and write)"
                val bootstrap = JSONObject()
                    .put("id", "bridge-bootstrap")
                    .put("action", "ping")
                    .put("args", JSONObject())
                val createBody = JSONObject()
                    .put("message", "Initialize AI developer bridge command file")
                    .put("content", Base64.encodeToString(bootstrap.toString(2).toByteArray(Charsets.UTF_8), Base64.NO_WRAP))
                    .put("branch", config.branch)
                requestJson(commandUrl, "PUT", config.token, createBody)
                stage = "4/4: повторное чтение созданной команды"
                requestJson(commandUrl + "?ref=" + config.branch, "GET", config.token)
            }
            context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit()
                .putString("last_command_sha", commandFile.optString("sha")).apply()
        } catch (error: Exception) {
            val accountHint = if (stage.contains("1/4b")) " (токен действителен; GitHub распознал аккаунт @" + authenticatedLogin + ", но не открыл ему этот репозиторий)" else ""
            throw IOException("Диагностика, " + stage + accountHint + ": " + (error.message ?: error.javaClass.simpleName), error)
        }
    }

    fun pollCommand(context: Context, config: Config): JSONObject? {
        val remote = requestJson(
            API + "/repos/" + config.repository + "/contents/" + COMMAND_PATH + "?ref=" + config.branch,
            "GET", config.token
        )
        val sha = remote.optString("sha")
        if (sha.isBlank()) return null
        val prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        val lastSha = prefs.getString("last_command_sha", null)
        if (lastSha == null) {
            prefs.edit().putString("last_command_sha", sha).apply()
            return null
        }
        if (lastSha == sha) return null
        prefs.edit().putString("last_command_sha", sha).apply()
        val encoded = remote.optString("content").replace("\n", "").replace("\r", "")
        return JSONObject(String(Base64.decode(encoded, Base64.DEFAULT), Charsets.UTF_8))
    }

    fun publishDeviceState(config: Config, state: JSONObject) {
        val existingSha = try {
            requestJson(
                API + "/repos/" + config.repository + "/contents/" + STATE_PATH + "?ref=" + config.branch,
                "GET", config.token
            ).optString("sha")
        } catch (error: Exception) {
            if (error.message?.contains("404") == true) null else throw error
        }
        val body = JSONObject()
            .put("message", "AI Bridge: update Android editor state")
            .put("content", Base64.encodeToString(state.toString(2).toByteArray(Charsets.UTF_8), Base64.NO_WRAP))
            .put("branch", config.branch)
        if (!existingSha.isNullOrBlank()) body.put("sha", existingSha)
        requestJson(API + "/repos/" + config.repository + "/contents/" + STATE_PATH, "PUT", config.token, body)
    }

    private fun requestJson(url: String, method: String, token: String, body: JSONObject? = null): JSONObject {
        val connection = (URL(url).openConnection() as HttpURLConnection).apply {
            requestMethod = method
            connectTimeout = 12_000
            readTimeout = 12_000
            setRequestProperty("Accept", "application/vnd.github+json")
            setRequestProperty("Authorization", "Bearer " + token)
            setRequestProperty("X-GitHub-Api-Version", "2022-11-28")
            setRequestProperty("User-Agent", "Unity-Mobile-Studio-AI-Bridge")
            if (body != null) {
                doOutput = true
                setRequestProperty("Content-Type", "application/json; charset=utf-8")
            }
        }
        try {
            if (body != null) connection.outputStream.use {
                it.write(body.toString().toByteArray(Charsets.UTF_8))
            }
            val code = connection.responseCode
            val stream = if (code in 200..299) connection.inputStream else connection.errorStream
            val response = stream?.bufferedReader()?.use { it.readText() }.orEmpty()
            if (code !in 200..299) {
                val detail = runCatching { JSONObject(response).optString("message") }
                    .getOrDefault(response.take(240))
                throw IOException("GitHub API " + code + ": " + detail)
            }
            return if (response.isBlank()) JSONObject() else JSONObject(response)
        } finally {
            connection.disconnect()
        }
    }

    private fun secretKey(): SecretKey {
        val store = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        if (!store.containsAlias(KEY_ALIAS)) {
            val generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
            val spec = KeyGenParameterSpec.Builder(
                KEY_ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT
            )
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setRandomizedEncryptionRequired(true)
                .build()
            generator.init(spec)
            generator.generateKey()
        }
        return store.getKey(KEY_ALIAS, null) as SecretKey
    }

    private fun encrypt(value: String): String {
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.ENCRYPT_MODE, secretKey())
        return Base64.encodeToString(cipher.iv + cipher.doFinal(value.toByteArray(Charsets.UTF_8)), Base64.NO_WRAP)
    }

    private fun decrypt(value: String): String {
        val packed = Base64.decode(value, Base64.NO_WRAP)
        require(packed.size > 12) { "Повреждён сохранённый токен" }
        val cipher = Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.DECRYPT_MODE, secretKey(), GCMParameterSpec(128, packed.copyOfRange(0, 12)))
        return String(cipher.doFinal(packed.copyOfRange(12, packed.size)), Charsets.UTF_8)
    }
}
"""
bridge_path.write_text(bridge_source)

# Add a public scene serializer without changing the existing save-file format.
store = store_path.read_text()
if "fun serialize(objects: List<SceneObject>)" not in store:
    serializer = """
    fun serialize(objects: List<SceneObject>): String {
        val root = JSONObject()
        root.put("format", "ums-scene")
        root.put("version", 2)
        val array = JSONArray()
        objects.forEach { o ->
            array.put(JSONObject().apply {
                put("id", o.id); put("name", o.name); put("type", o.type)
                put("x", o.x); put("y", o.y); put("z", o.z)
                put("rx", o.rx); put("ry", o.ry); put("rz", o.rz)
                put("sx", o.sx); put("sy", o.sy); put("sz", o.sz)
                put("color", o.color)
            })
        }
        root.put("objects", array)
        return root.toString(2)
    }
"""
    index = store.rfind("\n}")
    if index < 0:
        raise SystemExit("SceneStore closing brace not found")
    store = store[:index] + "\n" + serializer + store[index:]
    store_path.write_text(store)

main = main_path.read_text()
imports = [
    ("import android.os.Bundle", "import android.os.Bundle\nimport android.os.Build"),
    ("import androidx.compose.material.icons.filled.Add", "import androidx.compose.material.icons.filled.Add\nimport androidx.compose.material.icons.filled.CloudSync"),
    ("import androidx.compose.runtime.*", "import androidx.compose.runtime.*\nimport androidx.compose.runtime.rememberCoroutineScope"),
    ("import androidx.compose.ui.unit.sp", "import androidx.compose.ui.unit.sp\nimport androidx.compose.ui.text.input.PasswordVisualTransformation"),
    ("import com.unitymobilestudio.engine.SceneObject", "import com.unitymobilestudio.engine.GitHubDeveloperBridge\nimport com.unitymobilestudio.engine.SceneHistory\nimport com.unitymobilestudio.engine.SceneObject"),
    ("import com.unitymobilestudio.engine.ViewportView", "import com.unitymobilestudio.engine.ViewportView\nimport kotlinx.coroutines.Dispatchers\nimport kotlinx.coroutines.delay\nimport kotlinx.coroutines.isActive\nimport kotlinx.coroutines.launch\nimport kotlinx.coroutines.withContext\nimport org.json.JSONObject")
]
for old, new in imports:
    if old not in main:
        raise SystemExit("MainActivity import anchor not found: " + old)
    main = main.replace(old, new, 1)

state_anchor = '    val selected = remember(sceneRevision, selectedId) { scene.firstOrNull { it.id == selectedId } }\n'
state_addition = r'''    val selected = remember(sceneRevision, selectedId) { scene.firstOrNull { it.id == selectedId } }
    var showBridgeDialog by remember { mutableStateOf(false) }
    var bridgeConfig by remember { mutableStateOf(GitHubDeveloperBridge.loadConfig(context)) }
    var bridgeStatus by remember { mutableStateOf(if (bridgeConfig == null) "Не подключено" else "Подключено · синхронизация активна") }
    var bridgeRepository by remember { mutableStateOf("") }
    var bridgeToken by remember { mutableStateOf("") }
    val bridgeScope = rememberCoroutineScope()

    fun makeDeviceReport(lastCommand: String, commandResult: String): JSONObject {
        val version = runCatching {
            context.packageManager.getPackageInfo(context.packageName, 0).versionName ?: "unknown"
        }.getOrDefault("unknown")
        return JSONObject()
            .put("schema", "ums-ai-bridge/v1")
            .put("app", "Unity Mobile Studio")
            .put("appVersion", version)
            .put("timestampUtcMillis", System.currentTimeMillis())
            .put("device", JSONObject()
                .put("manufacturer", Build.MANUFACTURER)
                .put("model", Build.MODEL)
                .put("androidSdk", Build.VERSION.SDK_INT))
            .put("selectedObjectId", selectedId)
            .put("lastCommand", lastCommand)
            .put("commandResult", commandResult)
            .put("scene", JSONObject(SceneStore.serialize(scene.toList())))
    }

    fun applyBridgeCommand(command: JSONObject): String {
        val action = command.optString("action", "ping")
        val args = command.optJSONObject("args") ?: JSONObject()
        return runCatching {
            when (action) {
                "ping" -> "pong"
                "add_primitive" -> {
                    val type = args.optString("type", "Cube")
                    require(type in listOf("Cube", "Sphere", "Cylinder")) { "Неизвестный примитив" }
                    addPrimitive(type)
                    type + " добавлен"
                }
                "select_object" -> {
                    val target = args.optString("id", args.optString("name"))
                    val obj = scene.firstOrNull { it.id == target || it.name == target }
                        ?: error("Объект не найден: " + target)
                    selectedId = obj.id
                    status = "AI Bridge выбрал " + obj.name
                    "Выбран " + obj.name
                }
                "transform_delta" -> {
                    val requestedMode = args.optString("mode", "POSITION").uppercase()
                    mode = TransformMode.valueOf(requestedMode)
                    val axis = args.optString("axis", "X").uppercase()
                    require(axis in listOf("X", "Y", "Z")) { "Ось должна быть X, Y или Z" }
                    val delta = args.optDouble("delta", 0.25).toFloat().coerceIn(-10f, 10f)
                    editSelected(axis, delta)
                    "Изменён " + requestedMode + "." + axis + " на " + delta
                }
                "set_transform" -> {
                    val requestedMode = TransformMode.valueOf(args.optString("mode", "POSITION").uppercase())
                    val axis = args.optString("axis", "X").uppercase()
                    require(axis in listOf("X", "Y", "Z")) { "Ось должна быть X, Y или Z" }
                    val index = scene.indexOfFirst { it.id == selectedId }
                    require(index >= 0) { "Нет выбранного объекта" }
                    require(scene[index].type !in listOf("Camera", "Light")) { "Этот объект нельзя изменять" }
                    val value = args.optDouble("value", 0.0).toFloat()
                    val obj = scene[index]
                    val updated = when (requestedMode) {
                        TransformMode.POSITION -> when (axis) {
                            "X" -> obj.copy(x = value.coerceIn(-20f, 20f))
                            "Y" -> obj.copy(y = value.coerceIn(-2f, 20f))
                            else -> obj.copy(z = value.coerceIn(-20f, 20f))
                        }
                        TransformMode.ROTATION -> when (axis) {
                            "X" -> obj.copy(rx = value % 360f)
                            "Y" -> obj.copy(ry = value % 360f)
                            else -> obj.copy(rz = value % 360f)
                        }
                        TransformMode.SCALE -> when (axis) {
                            "X" -> obj.copy(sx = value.coerceIn(0.1f, 8f))
                            "Y" -> obj.copy(sy = value.coerceIn(0.1f, 8f))
                            else -> obj.copy(sz = value.coerceIn(0.1f, 8f))
                        }
                    }
                    scene[index] = updated
                    sceneRevision++
                    requestedMode.name + "." + axis + " установлено: " + value
                }
                "delete_selected" -> {
                    val index = scene.indexOfFirst { it.id == selectedId }
                    require(index >= 0 && scene[index].type !in listOf("Camera", "Light")) { "Нельзя удалить этот объект" }
                    val removed = scene.removeAt(index)
                    sceneRevision++
                    selectedId = scene.firstOrNull { it.type == "Cube" }?.id ?: scene.firstOrNull()?.id.orEmpty()
                    "Удалён " + removed.name
                }
                "save_scene" -> {
                    SceneStore.save(context, scene.toList())
                    "Сцена сохранена на устройстве"
                }
                "snapshot" -> "Состояние сцены отправлено"
                else -> error("Команда не поддерживается: " + action)
            }
        }.getOrElse { "Ошибка: " + (it.message ?: "неизвестная ошибка") }
    }

    LaunchedEffect(bridgeConfig) {
        val config = bridgeConfig ?: return@LaunchedEffect
        while (isActive) {
            try {
                val command = withContext(Dispatchers.IO) {
                    GitHubDeveloperBridge.pollCommand(context, config)
                }
                if (command != null) {
                    val commandId = command.optString("id", "unnamed")
                    val result = applyBridgeCommand(command)
                    val report = makeDeviceReport(commandId, result)
                    withContext(Dispatchers.IO) {
                        GitHubDeveloperBridge.publishDeviceState(config, report)
                    }
                    bridgeStatus = "Команда " + commandId + " выполнена · " + result
                    status = "AI Bridge · " + result
                }
            } catch (error: Exception) {
                bridgeStatus = "Связь: " + (error.message ?: "ошибка")
            }
            delay(8_000)
        }
    }

    // Debounce and publish local edits as well as remote command results.
    val bridgeSceneSnapshot = scene.toList()
    LaunchedEffect(bridgeConfig, bridgeSceneSnapshot, selectedId) {
        val config = bridgeConfig ?: return@LaunchedEffect
        delay(500)
        try {
            val report = makeDeviceReport("local_scene_update", "Сцена синхронизирована")
            withContext(Dispatchers.IO) {
                GitHubDeveloperBridge.publishDeviceState(config, report)
            }
        } catch (error: Exception) {
            bridgeStatus = "Синхронизация: " + (error.message ?: "ошибка")
        }
    }
'''
if "var sceneRevision by remember" not in main:
    state_addition = "    var sceneRevision by remember { mutableIntStateOf(0) }\n" + state_addition

if state_anchor in main:
    main = main.replace(state_anchor, state_addition, 1)
else:
    theme_position = main.find('    MaterialTheme(colorScheme = darkColorScheme(')
    if theme_position < 0:
        raise SystemExit("MainActivity insertion point not found")
    extra_state = state_addition.replace(state_anchor, "", 1)
    main = main[:theme_position] + extra_state + "\n" + main[theme_position:]

top_call = '''            TopBar(
                playing = playing,'''
top_call_new = '''            TopBar(
                playing = playing,
                onBridge = { showBridgeDialog = true },'''
if top_call not in main:
    raise SystemExit("TopBar call anchor not found")
main = main.replace(top_call, top_call_new, 1)

theme_anchor = '''    MaterialTheme(colorScheme = darkColorScheme('''
dialog = r'''
    if (showBridgeDialog) {
        AlertDialog(
            onDismissRequest = { showBridgeDialog = false },
            title = { Text("AI Developer Bridge") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text("Укажи приватный GitHub-репозиторий (owner/name). Снимок сцены и отчёт устройства будут записываться туда. Публичные репозитории блокируются.")
                    OutlinedTextField(
                        value = bridgeRepository,
                        onValueChange = { bridgeRepository = it },
                        label = { Text("GitHub repository") },
                        singleLine = true
                    )
                    OutlinedTextField(
                        value = bridgeToken,
                        onValueChange = { bridgeToken = it },
                        label = { Text("Fine-grained GitHub token") },
                        singleLine = true,
                        visualTransformation = PasswordVisualTransformation()
                    )
                    Text("Создай Fine-grained token только для этого приватного репозитория: Contents — Read and write. Токен останется на телефоне в Android Keystore. Не отправляй его в чат.", color = Muted, fontSize = 11.sp)
                    Text(bridgeStatus, color = Accent, fontSize = 11.sp)
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    bridgeScope.launch {
                        bridgeStatus = "Подключение к GitHub..."
                        try {
                            val config = GitHubDeveloperBridge.Config(
                                repository = bridgeRepository.trim(),
                                token = bridgeToken.trim()
                            )
                            withContext(Dispatchers.IO) {
                                GitHubDeveloperBridge.initialize(context, config)
                            }
                            GitHubDeveloperBridge.saveConfig(context, config)
                            withContext(Dispatchers.IO) {
                                GitHubDeveloperBridge.publishDeviceState(
                                    config, makeDeviceReport("connect", "Подключение успешно")
                                )
                            }
                            bridgeConfig = config
                            bridgeToken = ""
                            bridgeStatus = "Подключено · редактор синхронизируется"
                            showBridgeDialog = false
                        } catch (error: Exception) {
                            bridgeStatus = "Ошибка подключения: " + (error.message ?: "проверь токен и права")
                        }
                    }
                }) { Text("Подключить") }
            },
            dismissButton = {
                Row {
                    if (bridgeConfig != null) {
                        TextButton(onClick = {
                            GitHubDeveloperBridge.disconnect(context)
                            bridgeConfig = null
                            bridgeStatus = "Отключено"
                            bridgeToken = ""
                        }) { Text("Отключить") }
                    }
                    TextButton(onClick = { showBridgeDialog = false }) { Text("Закрыть") }
                }
            }
        )
    }

'''
if theme_anchor not in main:
    raise SystemExit("Theme anchor not found")
main = main.replace(theme_anchor, dialog + theme_anchor, 1)

top_sig_old = '''private fun TopBar(playing: Boolean, onSave: () -> Unit, onLoad: () -> Unit, onPlay: () -> Unit) {'''
top_sig_new = '''private fun TopBar(playing: Boolean, onBridge: () -> Unit, onSave: () -> Unit, onLoad: () -> Unit, onPlay: () -> Unit) {'''
if top_sig_old not in main:
    raise SystemExit("TopBar signature not found")
main = main.replace(top_sig_old, top_sig_new, 1)
top_button = '''        IconButton(onClick = onLoad, modifier = Modifier.size(36.dp))'''
if top_button not in main:
    raise SystemExit("TopBar button not found")
main = main.replace(
    top_button,
    '''        IconButton(onClick = onBridge, modifier = Modifier.size(36.dp)) { Icon(Icons.Default.CloudSync, "AI Bridge", tint = Muted) }
''' + top_button,
    1
)
main_path.write_text(main)

# Add network permission; keep all existing application flags.
manifest = manifest_path.read_text()
if "android.permission.INTERNET" not in manifest:
    manifest = manifest.replace(
        '<manifest xmlns:android="http://schemas.android.com/apk/res/android">',
        '<manifest xmlns:android="http://schemas.android.com/apk/res/android">\n    <uses-permission android:name="android.permission.INTERNET" />'
    )
manifest_path.write_text(manifest)

# Keep the separate package identity from v0.6, bump its version for the bridge build.
gradle = gradle_path.read_text()
gradle = gradle.replace(
    'applicationId = "com.unitymobilestudio.next"',
    'applicationId = "com.unitymobilestudio.bridge"'
)
gradle = gradle.replace("versionCode = 2", "versionCode = 6")
gradle = gradle.replace('versionName = "0.6.0"', 'versionName = "0.9.0"')
gradle_path.write_text(gradle)

print("Applied AI Developer Bridge.")


# Undo/Redo history foundation for immutable scene snapshots.
history_path = root / "java/com/unitymobilestudio/engine/SceneHistory.kt"
history_source = r"""
package com.unitymobilestudio.engine

/**
 * Bounded undo/redo history for editor scene snapshots.
 * Call checkpoint() immediately before a user-visible scene mutation.
 */
class SceneHistory(
    private val capacity: Int = 100
) {
    data class Snapshot(
        val objects: List<SceneObject>,
        val selectedId: String
    )

    companion object {
        val shared = SceneHistory(100)
    }

    private val undoStack = ArrayDeque<Snapshot>()
    private val redoStack = ArrayDeque<Snapshot>()

    init {
        require(capacity > 0) { "History capacity must be positive" }
    }

    fun checkpoint(objects: List<SceneObject>, selectedId: String) {
        undoStack.addLast(Snapshot(objects.toList(), selectedId))
        while (undoStack.size > capacity) undoStack.removeFirst()
        redoStack.clear()
    }

    fun undo(currentObjects: List<SceneObject>, currentSelectedId: String): Snapshot? {
        if (undoStack.isEmpty()) return null
        redoStack.addLast(Snapshot(currentObjects.toList(), currentSelectedId))
        return undoStack.removeLast()
    }

    fun redo(currentObjects: List<SceneObject>, currentSelectedId: String): Snapshot? {
        if (redoStack.isEmpty()) return null
        undoStack.addLast(Snapshot(currentObjects.toList(), currentSelectedId))
        while (undoStack.size > capacity) undoStack.removeFirst()
        return redoStack.removeLast()
    }

    fun canUndo(): Boolean = undoStack.isNotEmpty()
    fun canRedo(): Boolean = redoStack.isNotEmpty()

    fun clear() {
        undoStack.clear()
        redoStack.clear()
    }
}
"""
history_path.write_text(history_source)


# Connect bounded scene history to the editor UI and all primary scene mutations.
main = main_path.read_text()

history_anchor = '    var sceneRevision by remember { mutableIntStateOf(0) }\n'
history_ui = r'''    val sceneHistory = remember { SceneHistory.shared }
    val canUndo = remember(sceneRevision, selectedId) { sceneHistory.canUndo() }
    val canRedo = remember(sceneRevision, selectedId) { sceneHistory.canRedo() }

    fun restoreHistory(snapshot: SceneHistory.Snapshot?) {
        if (snapshot == null) return
        scene.clear()
        scene.addAll(snapshot.objects)
        selectedId = snapshot.selectedId
        sceneRevision++
    }

    fun undoScene() {
        restoreHistory(sceneHistory.undo(scene.toList(), selectedId))
    }

    fun redoScene() {
        restoreHistory(sceneHistory.redo(scene.toList(), selectedId))
    }
'''
if "val sceneHistory = remember" not in main:
    if history_anchor not in main:
        raise SystemExit("SceneHistory insertion anchor missing in MainActivity")
    main = main.replace(history_anchor, history_anchor + history_ui, 1)

bridge_call = '                onBridge = { showBridgeDialog = true },'
history_call = '''                onBridge = { showBridgeDialog = true },
                onUndo = { undoScene() },
                onRedo = { redoScene() },
                canUndo = canUndo,
                canRedo = canRedo,'''
if "onUndo = { undoScene() }" not in main:
    if bridge_call not in main:
        raise SystemExit("TopBar bridge callback anchor missing")
    main = main.replace(bridge_call, history_call, 1)

old_sig = 'private fun TopBar(playing: Boolean, onBridge: () -> Unit, onSave: () -> Unit, onLoad: () -> Unit, onPlay: () -> Unit) {'
new_sig = 'private fun TopBar(playing: Boolean, onBridge: () -> Unit, onUndo: () -> Unit, onRedo: () -> Unit, canUndo: Boolean, canRedo: Boolean, onSave: () -> Unit, onLoad: () -> Unit, onPlay: () -> Unit) {'
if old_sig in main:
    main = main.replace(old_sig,new_sig,1)
elif new_sig not in main:
    raise SystemExit("TopBar signature did not match the known source")
load_button = '        IconButton(onClick = onLoad, modifier = Modifier.size(36.dp))'
buttons = '''        IconButton(onClick = onUndo, enabled = canUndo, modifier = Modifier.size(36.dp)) {
            Text("↶", fontSize = 22.sp, color = if (canUndo) Color.White else Muted)
        }
        IconButton(onClick = onRedo, enabled = canRedo, modifier = Modifier.size(36.dp)) {
            Text("↷", fontSize = 22.sp, color = if (canRedo) Color.White else Muted)
        }
''' + load_button
if "onClick = onUndo" not in main:
    if load_button not in main:
        raise SystemExit("TopBar load button anchor missing")
    main = main.replace(load_button,buttons,1)

import re

def add_history_before(pattern: str, label: str):
    global main
    updated, count = re.subn(
        pattern,
        lambda match: match.group(1) + "SceneHistory.shared.checkpoint(scene.toList(), selectedId)\n" + match.group(0),
        main,
        count=1,
        flags=re.MULTILINE
    )
    if count != 1:
        raise SystemExit("Mutation anchor missing: " + label)
    main = updated

# Match the actual Kotlin statements independent of indentation or formatting.
add_history_before(r'^([ \t]*)scene\.add\(obj\);', "add primitive")
add_history_before(r'^([ \t]*)scene\[currentIndex\] = updated$', "transform object")
add_history_before(r'^([ \t]*)scene\.removeAt\(index\);', "delete object")
add_history_before(r'^([ \t]*)scene\[index\] = updated$', "AI Bridge transform")
add_history_before(r'^([ \t]*)val removed = scene\.removeAt\(index\)$', "AI Bridge delete")

load_anchor = 'scene.clear(); scene.addAll(loaded); sceneRevision++; selectedId = scene.firstOrNull()?.id.orEmpty()'
load_replacement = 'scene.clear(); scene.addAll(loaded); sceneHistory.clear(); sceneRevision++; selectedId = scene.firstOrNull()?.id.orEmpty()'
if load_anchor in main:
    main = main.replace(load_anchor,load_replacement,1)
else:
    # Loading a scene may use a different local variable name in older source snapshots.
    # This is optional; do not block APK compilation if no matching load statement exists.
    print("Scene load history reset skipped; no matching one-line loader found.")

main_path.write_text(main)
print("Integrated Undo/Redo history into the Unity Mobile Studio editor.")

# Add fast object duplication to the mobile editor and AI Bridge.
main = main_path.read_text()
redo_anchor = '''    fun redoScene() {
        restoreHistory(sceneHistory.redo(scene.toList(), selectedId))
    }
'''
duplicate_function = r'''    fun duplicateSelectedObject() {
        val original = scene.firstOrNull { it.id == selectedId } ?: return
        SceneHistory.shared.checkpoint(scene.toList(), selectedId)
        val duplicate = original.copy(
            id = java.util.UUID.randomUUID().toString(),
            name = original.name + " Copy",
            x = original.x + 1f
        )
        scene.add(duplicate)
        selectedId = duplicate.id
        sceneRevision++
        status = "Создан дубликат: " + duplicate.name
    }
'''
if "fun duplicateSelectedObject()" not in main:
    if redo_anchor not in main:
        raise SystemExit("Duplicate object insertion point missing")
    main = main.replace(redo_anchor, redo_anchor + duplicate_function, 1)

redo_call = '                onRedo = { redoScene() },'
duplicate_call = redo_call + '\n                onDuplicate = { duplicateSelectedObject() },'
if "onDuplicate = { duplicateSelectedObject() }" not in main:
    if redo_call not in main:
        raise SystemExit("TopBar redo callback missing")
    main = main.replace(redo_call, duplicate_call, 1)

old_sig = 'private fun TopBar(playing: Boolean, onBridge: () -> Unit, onUndo: () -> Unit, onRedo: () -> Unit, canUndo: Boolean, canRedo: Boolean, onSave: () -> Unit, onLoad: () -> Unit, onPlay: () -> Unit) {'
new_sig = 'private fun TopBar(playing: Boolean, onBridge: () -> Unit, onUndo: () -> Unit, onRedo: () -> Unit, onDuplicate: () -> Unit, canUndo: Boolean, canRedo: Boolean, onSave: () -> Unit, onLoad: () -> Unit, onPlay: () -> Unit) {'
if old_sig in main:
    main = main.replace(old_sig, new_sig, 1)
elif new_sig not in main:
    raise SystemExit("TopBar signature for duplicate button missing")

load_button = '        IconButton(onClick = onLoad, modifier = Modifier.size(36.dp))'
duplicate_button = '''        IconButton(onClick = onDuplicate, modifier = Modifier.size(36.dp)) {
            Text("⧉", fontSize = 20.sp, color = Color.White)
        }
''' + load_button
if "onClick = onDuplicate" not in main:
    if load_button not in main:
        raise SystemExit("TopBar load button anchor missing for duplicate control")
    main = main.replace(load_button, duplicate_button, 1)

bridge_delete = '                "delete_selected" -> {'
bridge_duplicate = '''                "duplicate_selected" -> {
                    duplicateSelectedObject()
                    "Создан дубликат объекта"
                }
''' + bridge_delete
if '"duplicate_selected" -> {' not in main:
    if bridge_delete not in main:
        raise SystemExit("AI Bridge delete action anchor missing for duplication command")
    main = main.replace(bridge_delete, bridge_duplicate, 1)

main_path.write_text(main)
print("Added duplicate object control and AI Bridge command.")

