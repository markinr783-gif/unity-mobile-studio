package com.markin.unrealmobile

import android.app.Activity
import android.app.AlertDialog
import android.content.ContentValues
import android.content.res.AssetManager
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.Color
import android.net.Uri
import android.opengl.GLES20
import android.opengl.GLSurfaceView
import android.opengl.Matrix
import android.text.InputType
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.provider.MediaStore
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.PixelCopy
import android.widget.Button
import android.widget.EditText
import android.widget.HorizontalScrollView
import android.widget.LinearLayout
import android.widget.TextView
import android.widget.Toast
import org.json.JSONArray
import org.json.JSONObject
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.FloatBuffer
import javax.microedition.khronos.egl.EGLConfig
import javax.microedition.khronos.opengles.GL10
import kotlin.math.sqrt
import kotlin.math.sin
import kotlin.math.cos

private const val MAX_SAVED_LEVEL_BYTES = 32_000_000
private const val MAX_AI_COMMAND_CHARS = 64_000
private const val MAX_WORLD_ACTORS = 4_096
private const val MAX_ACTOR_MESH_FLOATS = 300_000
private const val MAX_TOTAL_MESH_FLOATS = 900_000
private const val BANK_BOX_FLOATS = 108
private const val GAME_PHOTO_RELATIVE_PATH = "Pictures/BadThefAuto/"
private const val CITY_MATERIAL_TEXTURE_WIDTH = 512
private const val CITY_MATERIAL_TEXTURE_HEIGHT = 512
private const val CITY_MATERIAL_TEXTURE_BYTES = CITY_MATERIAL_TEXTURE_WIDTH * CITY_MATERIAL_TEXTURE_HEIGHT * 3

class MainActivity : Activity() {
    private lateinit var title: TextView
    private lateinit var viewport: GLSurfaceView
    private lateinit var renderer: WorldRenderer
    private val importRequest = 52
    // Stop held movement controls when Android pauses or destroys this Activity.
    private val stopMovementActions = mutableListOf<() -> Unit>()
    // Keep the mission/status line in sync with world AI and mission progression.
    private val hudRefresh = object : Runnable {
        override fun run() {
            if (::title.isInitialized && ::renderer.isInitialized) {
                title.text = "BAD THEF AUTO\n" + renderer.statusText()
                title.postDelayed(this, 500L)
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = Color.rgb(18, 24, 34)
        window.navigationBarColor = Color.rgb(18, 24, 34)
        // Give the game viewport the full display; system bars overlapped the HUD.
        window.decorView.systemUiVisibility =
            View.SYSTEM_UI_FLAG_FULLSCREEN or
            View.SYSTEM_UI_FLAG_HIDE_NAVIGATION or
            View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or
            View.SYSTEM_UI_FLAG_LAYOUT_STABLE
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(23, 29, 40))
        }
        title = TextView(this).apply {
            setTextColor(Color.WHITE)
            textSize = 10f
            maxLines = 6
            setLineSpacing(0f, 1.0f)
            setPadding(12, 6, 12, 6)
            setBackgroundColor(Color.rgb(18, 24, 34))
        }
        root.addView(title)

        renderer = WorldRenderer(assets)
        // Load bundled 3D city content before restoring a save or starting the campaign.
        runCatching {
            val cityPack = assets.open("city_expansion.obj").bufferedReader().use { it.readText() }
            check(renderer.setCityExpansionPack(cityPack)) { "City expansion asset is invalid" }
        }.onFailure { error ->
            android.util.Log.e("BadThefAuto", "Optional city expansion pack could not be loaded", error)
        }
        val savedLevel = getSharedPreferences("unrealmobile", MODE_PRIVATE).getString("level", null)
        val savedCity = savedLevel?.let {
            runCatching { JSONObject(it).optString("worldMode") == "city" }.getOrDefault(false)
        } ?: false
        // Saves created by the old editor-first build have no campaign marker.
        // Do not reopen those editor sessions as if they were a finished game save.
        val campaignSave = savedLevel?.let {
            // load() supports campaign saves from version 4 onward; older editor saves
            // have no compatible story state and must start the prologue instead.
            runCatching { JSONObject(it).optInt("storyVersion", 0) >= 4 }.getOrDefault(false)
        } ?: false
        val startFreshCampaign = !savedCity || !campaignSave
        if (!startFreshCampaign) {
            renderer.load(savedLevel!!)
            if (!renderer.playing) renderer.togglePlay()
        } else {
            // First launch or an editor-era save: enter the North Yankton story, not the editor.
            renderer.startCityGame()
        }
        viewport = GLSurfaceView(this).apply {
            setEGLContextClientVersion(2)
            setRenderer(renderer)
            renderMode = GLSurfaceView.RENDERMODE_CONTINUOUSLY
            var cameraMultiTouch = false
            setOnTouchListener { _, event ->
                // Two-finger gestures are reserved for system gestures; only a single
                // finger rotates the camera. Re-seed the camera when returning to one finger
                // so the view never jumps after a pointer is lifted.
                when (event.actionMasked) {
                    MotionEvent.ACTION_DOWN -> {
                        cameraMultiTouch = false
                        renderer.touch(event.x, event.y, true)
                        true
                    }
                    MotionEvent.ACTION_POINTER_DOWN -> {
                        cameraMultiTouch = true
                        renderer.endTouch()
                        true
                    }
                    MotionEvent.ACTION_MOVE -> {
                        if (event.pointerCount == 1 && !cameraMultiTouch) {
                            renderer.touch(event.x, event.y, false)
                        }
                        true
                    }
                    MotionEvent.ACTION_POINTER_UP -> {
                        if (event.pointerCount == 2) {
                            val remaining = if (event.actionIndex == 0) 1 else 0
                            renderer.touch(event.getX(remaining), event.getY(remaining), true)
                            cameraMultiTouch = false
                        }
                        true
                    }
                    MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                        cameraMultiTouch = false
                        renderer.endTouch()
                        true
                    }
                    else -> true
                }
            }
        }
        root.addView(viewport, LinearLayout.LayoutParams(-1, 0, 1f))

        val tools = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
        }
        val toolScroll = HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            isHorizontalFadingEdgeEnabled = true
            setContentDescription("Панель действий. Проведите влево или вправо, чтобы увидеть остальные команды")
            addView(tools)
        }
        fun refresh(message: String? = null) {
            title.text = "BAD THEF AUTO\n" + (message ?: renderer.statusText())
        }
        fun tool(label: String, action: () -> Unit) {
            val button = Button(this).apply {
                text = label
                isAllCaps = false
                textSize = 11f
                minWidth = 0
                minimumWidth = 0
                minHeight = 38
                setPadding(7, 0, 7, 0)
                setOnClickListener { action() }
            }
            tools.addView(button, LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            ).apply {
                marginStart = 2
                marginEnd = 2
            })
        }
        val developerTools = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
        }
        val developerScroll = HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            visibility = android.view.View.GONE
            addView(developerTools)
        }
        fun devTool(label: String, action: () -> Unit) {
            developerTools.addView(Button(this).apply {
                text = label
                isAllCaps = false
                setOnClickListener { action() }
            })
        }
        tool("Talk") { refresh(renderer.interactNearby()) }
        tool("Phone") {
            AlertDialog.Builder(this)
                .setTitle("MICHAEL'S PHONE")
                .setItems(arrayOf("Contacts")) { _, _ ->
                    AlertDialog.Builder(this)
                        .setTitle("CONTACTS")
                        .setItems(arrayOf("Detonate")) { _, _ ->
                            AlertDialog.Builder(this)
                                .setTitle("DETONATE")
                                .setMessage("Позвонить контакту Detonate и активировать заряд у хранилища?")
                                .setNegativeButton("Отмена", null)
                                .setPositiveButton("CALL") { _, _ -> refresh(renderer.detonateCharge()) }
                                .show()
                        }
                        .setNegativeButton("Назад", null)
                        .show()
                }
                .setNegativeButton("Закрыть", null)
                .show()
        }
        tool("Журнал") {
            AlertDialog.Builder(this)
                .setTitle("BAD THEF AUTO · СЮЖЕТ И ЦЕЛИ")
                .setMessage(renderer.storyText())
                .setPositiveButton("ПОНЯТНО", null)
                .setNegativeButton("ЗАКРЫТЬ", null)
                .show()
        }
        tool("Фото") { captureGamePhoto() }
        tool("Галерея") { showGamePhotoGallery() }
        devTool("AI Bridge") { showAiBridge() }
        devTool("Add Wall") { renderer.addActor(1); refresh() }
        devTool("Add Coin") { renderer.addActor(2); refresh() }
        devTool("Add Enemy") { renderer.addActor(3); refresh() }
        devTool("Add Ramp") { renderer.addActor(36); refresh("RAMP ADDED") }
        devTool("Bank Scene") { renderer.buildBankKit(); refresh("BANK INTERIOR KIT") }
        devTool("City World") { renderer.startCityGame(); refresh("CITY FREE ROAM") }
        tool("Drive") { refresh(renderer.vehicleActionText()) }
        tool("Run") { refresh(renderer.toggleSprint()) }
        tool("Cover") { refresh(renderer.toggleCover()) }
        tool("Heal") { refresh(renderer.useMedkit()) }
        tool("Fire") { refresh(renderer.fireWeapon()) }
        tool("Reload") { refresh(renderer.reloadWeapon()) }
        tool("Buy") { refresh(renderer.buyMedkit()) }
        tool("Garage") { refresh(renderer.garageAction()) }
        tool("Heroes") {
            val choices = renderer.heroChoices()
            val names = choices.map { it.first }.toTypedArray()
            AlertDialog.Builder(this)
                .setTitle("ВЫБРАТЬ ГЕРОЯ")
                .setItems(names) { _, which -> refresh(renderer.selectHero(choices[which].second)) }
                .setNegativeButton("Закрыть", null)
                .show()
        }
        // Keep editor commands out of normal gameplay. Long-press the HUD title
        // to reveal developer tools in development builds.
        title.setOnLongClickListener {
            developerScroll.visibility = if (developerScroll.visibility == View.VISIBLE) View.GONE else View.VISIBLE
            Toast.makeText(this, if (developerScroll.visibility == View.VISIBLE) "DEVELOPER TOOLS" else "GAME MODE", Toast.LENGTH_SHORT).show()
            true
        }
        devTool("Day / Night") { refresh(renderer.toggleLighting()) }
        devTool("Import OBJ") {
            val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
                addCategory(Intent.CATEGORY_OPENABLE)
                type = "*/*"
            }
            startActivityForResult(intent, importRequest)
        }
        devTool("Play / Edit") { renderer.togglePlay(); refresh() }
        devTool("Grid") { renderer.toggleGrid(); refresh() }
        devTool("New Level") { renderer.startCityGame(); refresh("NEW CITY SESSION") }
        devTool("Save") {
            getSharedPreferences("unrealmobile", MODE_PRIVATE).edit()
                .putString("level", renderer.save()).apply()
            Toast.makeText(this, "Level saved on this phone", Toast.LENGTH_SHORT).show()
            refresh("LEVEL SAVED")
        }
        root.addView(toolScroll)
        root.addView(developerScroll)

        val pad = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            setPadding(4, 3, 4, 5)
        }
        fun moveButton(label: String, dx: Float, dz: Float) {
            val repeatHandler = Handler(Looper.getMainLooper())
            var held = false
            fun moveOnce(step: Float) {
                // Movement buttons recover if a save was paused in editor mode.
                if (!renderer.playing) renderer.togglePlay()
                val moved = renderer.movePlayer(dx * step, dz * step)
                refresh(if (moved) null else "CANNOT MOVE HERE")
            }
            val repeatMove = object : Runnable {
                override fun run() {
                    if (!held) return
                    moveOnce(0.12f)
                    repeatHandler.postDelayed(this, 85L)
                }
            }
            val stopMovement = {
                held = false
                repeatHandler.removeCallbacks(repeatMove)
            }
            synchronized(stopMovementActions) { stopMovementActions.add(stopMovement) }
            pad.addView(Button(this).apply {
                text = label
                isAllCaps = false
                minWidth = 62
                // Consume the complete touch sequence ourselves. This avoids relying on
                // Button's click synthesis while a long press is driving continuous movement.
                setOnTouchListener { _, event ->
                    when (event.actionMasked) {
                        MotionEvent.ACTION_DOWN -> {
                            held = true
                            moveOnce(0.18f)
                            repeatHandler.removeCallbacks(repeatMove)
                            repeatHandler.postDelayed(repeatMove, 180L)
                            true
                        }
                        MotionEvent.ACTION_MOVE -> true
                        MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                            stopMovement()
                            true
                        }
                        else -> true
                    }
                }
            }, LinearLayout.LayoutParams(0, -2, 1f))
        }
        moveButton("LEFT", -0.35f, 0f)
        moveButton("UP", 0f, -0.35f)
        moveButton("DOWN", 0f, 0.35f)
        moveButton("RIGHT", 0.35f, 0f)
        root.addView(pad)
        setContentView(root)
        // Keep the HUD and touch controls clear of Android's status/navigation bars,
        // including edge-to-edge layouts on newer Android versions.
        root.setOnApplyWindowInsetsListener { view, insets ->
            view.setPadding(
                insets.systemWindowInsetLeft,
                insets.systemWindowInsetTop,
                insets.systemWindowInsetRight,
                insets.systemWindowInsetBottom
            )
            insets.consumeSystemWindowInsets()
        }
        root.requestApplyInsets()
        refresh()
        // New campaign opening: show the player why the crew is here before gameplay.
        // Returning players keep their saved progress and are not interrupted.
        if (startFreshCampaign) {
            AlertDialog.Builder(this)
                .setTitle("BAD THEF AUTO · ПРОЛОГ")
                .setMessage(
                    "ЛЮДЕНДОРФ, СЕВЕРНЫЙ ЯНКТОН — 2004 ГОД\n\n" +
                    "Метель заметает улицы. Внутри банка Майкл держит заложников под контролем, " +
                    "Брэд следит за выходом, а Тревор готовится пробраться к хранилищу. " +
                    "План прост: забрать деньги и исчезнуть до приезда полиции.\n\n" +
                    "Но у каждого в этой команде свой характер. Майкл хочет, чтобы всё шло по плану. " +
                    "Тревор не терпит приказов. Брэд надеется, что после этого дела они наконец уедут.\n\n" +
                    "Ты играешь за Майкла. Поговори с Брэдом кнопкой TALK, чтобы начать ограбление. " +
                    "Следи за вкладкой ЖУРНАЛ — там история и текущая цель."
                )
                .setPositiveButton("НАЧАТЬ ПРОЛОГ", null)
                .setCancelable(false)
                .show()
        }
        title.post(hudRefresh)
        handleIncomingBridgeIntent(intent)
    }

    private fun handleIncomingBridgeIntent(incoming: Intent?) {
        if (incoming?.action != Intent.ACTION_SEND || incoming.type != "text/plain") return
        val script = incoming.getStringExtra(Intent.EXTRA_TEXT)?.trim() ?: return
        if (!script.startsWith("{")) return
        try {
            val message = renderer.executeCommands(script)
            getSharedPreferences("unrealmobile", MODE_PRIVATE).edit()
                .putString("level", renderer.save()).apply()
            title.text = "BAD THEF AUTO\nSHARED AI: $message"
            Toast.makeText(this, "AI Bridge: $message", Toast.LENGTH_LONG).show()
        } catch (error: Exception) {
            Toast.makeText(this, "AI Bridge: " + error.message, Toast.LENGTH_LONG).show()
        }
    }

    override fun onNewIntent(incoming: Intent) {
        super.onNewIntent(incoming)
        setIntent(incoming)
        handleIncomingBridgeIntent(incoming)
    }


    private fun showAiBridge() {
        val editor = EditText(this).apply {
            setText("{\"version\":1,\"commands\":[{\"op\":\"add\",\"type\":\"coin\"},{\"op\":\"add\",\"type\":\"wall\"}]}")
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_MULTI_LINE or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
            gravity = Gravity.TOP
            minLines = 7
            maxLines = 12
            setPadding(18, 14, 18, 14)
        }
        val dialog = AlertDialog.Builder(this)
            .setTitle("AI Bridge · Unreal")
            .setMessage("Вставь сюда команды для игрового уровня. Кнопка «Передать сцену» отправит описание уровня в ChatGPT через меню Android.")
            .setView(editor)
            .setNegativeButton("Закрыть", null)
            .setNeutralButton("Передать сцену", null)
            .setPositiveButton("Выполнить", null)
            .create()
        dialog.setOnShowListener {
            dialog.getButton(AlertDialog.BUTTON_NEUTRAL).setOnClickListener {
                val share = Intent(Intent.ACTION_SEND).apply {
                    type = "text/plain"
                    putExtra(Intent.EXTRA_SUBJECT, "Unreal Mobile level")
                    putExtra(Intent.EXTRA_TEXT, renderer.exportState())
                }
                startActivity(Intent.createChooser(share, "Передать уровень в ChatGPT"))
            }
            dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener {
                try {
                    val message = renderer.executeCommands(editor.text.toString())
                    getSharedPreferences("unrealmobile", MODE_PRIVATE).edit()
                        .putString("level", renderer.save()).apply()
                    title.text = "BAD THEF AUTO\nAI: $message"
                    Toast.makeText(this, message, Toast.LENGTH_LONG).show()
                    dialog.dismiss()
                } catch (error: Exception) {
                    Toast.makeText(this, "Команды не выполнены: " + error.message, Toast.LENGTH_LONG).show()
                }
            }
        }
        dialog.show()
    }

    private fun readObjFileLimited(uri: android.net.Uri, maxBytes: Int = 2_000_000): String? {
        val input = contentResolver.openInputStream(uri) ?: return null
        return input.use { stream ->
            val output = java.io.ByteArrayOutputStream(minOf(maxBytes, 8_192))
            val buffer = ByteArray(8_192)
            var totalBytes = 0
            while (true) {
                val count = stream.read(buffer)
                if (count < 0) break
                if (count == 0) continue
                // Stop while streaming; never load an oversized OBJ into phone memory.
                if (totalBytes > maxBytes - count) return@use null
                output.write(buffer, 0, count)
                totalBytes += count
            }
            output.toString(Charsets.UTF_8.name())
        }
    }

    @Deprecated("Use of the document picker result callback")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == importRequest && resultCode == RESULT_OK) {
            val uri = data?.data
            if (uri != null) {
                try {
                    val source = readObjFileLimited(uri)
                    if (source == null) {
                        Toast.makeText(this, "OBJ file is unavailable or exceeds the 2 MB limit", Toast.LENGTH_LONG).show()
                    } else {
                        val imported = renderer.importObj(source)
                        Toast.makeText(this, if (imported) "3D model imported into the level" else "Could not read this OBJ model", Toast.LENGTH_LONG).show()
                    }
                    title.text = "BAD THEF AUTO\n" + renderer.statusText()
                } catch (error: Exception) {
                    Toast.makeText(this, "Import failed: " + error.message, Toast.LENGTH_LONG).show()
                }
            }
        }
    }


    @Volatile
    private var photoCapturePending = false

    // Copy only the live 3D surface: Android buttons and HUD are kept out of game photos.
    private fun captureGamePhoto() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) {
            Toast.makeText(this, "Для альбома BadThefAuto требуется Android 10 или новее", Toast.LENGTH_LONG).show()
            return
        }
        if (photoCapturePending) {
            Toast.makeText(this, "Снимок уже сохраняется", Toast.LENGTH_SHORT).show()
            return
        }
        if (!::viewport.isInitialized || viewport.width <= 0 || viewport.height <= 0) {
            Toast.makeText(this, "Игровая сцена ещё не готова к снимку", Toast.LENGTH_SHORT).show()
            return
        }

        val bitmap = try {
            Bitmap.createBitmap(viewport.width, viewport.height, Bitmap.Config.ARGB_8888)
        } catch (error: Exception) {
            Toast.makeText(this, "Не удалось подготовить снимок: " + (error.message ?: "ошибка памяти"), Toast.LENGTH_LONG).show()
            return
        }
        photoCapturePending = true
        try {
            PixelCopy.request(viewport, bitmap, { result ->
                if (result != PixelCopy.SUCCESS) {
                    photoCapturePending = false
                    bitmap.recycle()
                    Toast.makeText(this, "Не удалось захватить кадр игры (код $result)", Toast.LENGTH_LONG).show()
                } else {
                    Thread({
                        try {
                            storeGamePhoto(bitmap)
                            runOnUiThread {
                                photoCapturePending = false
                                Toast.makeText(
                                    this,
                                    "Фото сохранено: Pictures/BadThefAuto",
                                    Toast.LENGTH_LONG
                                ).show()
                            }
                        } catch (error: Exception) {
                            runOnUiThread {
                                photoCapturePending = false
                                Toast.makeText(
                                    this,
                                    "Ошибка сохранения фото: " + (error.message ?: "неизвестная ошибка"),
                                    Toast.LENGTH_LONG
                                ).show()
                            }
                        } finally {
                            bitmap.recycle()
                        }
                    }, "BadThefAutoPhotoSave").start()
                }
            }, Handler(Looper.getMainLooper()))
        } catch (error: Exception) {
            photoCapturePending = false
            bitmap.recycle()
            Toast.makeText(this, "Камера недоступна: " + (error.message ?: "ошибка захвата"), Toast.LENGTH_LONG).show()
        }
    }

    // MediaStore creates the album automatically and makes saved images visible to Gallery apps.
    private fun storeGamePhoto(bitmap: Bitmap): Uri {
        val values = ContentValues().apply {
            put(MediaStore.Images.Media.DISPLAY_NAME, "BadThefAuto_${System.currentTimeMillis()}.jpg")
            put(MediaStore.Images.Media.MIME_TYPE, "image/jpeg")
            put(MediaStore.Images.Media.RELATIVE_PATH, GAME_PHOTO_RELATIVE_PATH)
            put(MediaStore.Images.Media.IS_PENDING, 1)
        }
        val uri = contentResolver.insert(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, values)
            ?: throw IllegalStateException("Android не создал запись для фотографии")
        try {
            val stream = contentResolver.openOutputStream(uri, "w")
                ?: throw IllegalStateException("Не удалось открыть файл фотографии")
            stream.use {
                if (!bitmap.compress(Bitmap.CompressFormat.JPEG, 94, it)) {
                    throw IllegalStateException("Не удалось закодировать JPEG")
                }
            }
            val ready = ContentValues().apply {
                put(MediaStore.Images.Media.IS_PENDING, 0)
            }
            if (contentResolver.update(uri, ready, null, null) <= 0) {
                throw IllegalStateException("Не удалось завершить сохранение фотографии")
            }
            return uri
        } catch (error: Exception) {
            contentResolver.delete(uri, null, null)
            throw error
        }
    }

    private fun showGamePhotoGallery() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) {
            Toast.makeText(this, "Альбом BadThefAuto доступен на Android 10 и новее", Toast.LENGTH_LONG).show()
            return
        }
        val photos = mutableListOf<Pair<Uri, String>>()
        try {
            val projection = arrayOf(
                MediaStore.Images.Media._ID,
                MediaStore.Images.Media.DISPLAY_NAME
            )
            val selection = "${MediaStore.Images.Media.RELATIVE_PATH} = ?"
            contentResolver.query(
                MediaStore.Images.Media.EXTERNAL_CONTENT_URI,
                projection,
                selection,
                arrayOf(GAME_PHOTO_RELATIVE_PATH),
                "${MediaStore.Images.Media.DATE_ADDED} DESC"
            )?.use { cursor ->
                val idColumn = cursor.getColumnIndexOrThrow(MediaStore.Images.Media._ID)
                val nameColumn = cursor.getColumnIndexOrThrow(MediaStore.Images.Media.DISPLAY_NAME)
                while (cursor.moveToNext()) {
                    val id = cursor.getLong(idColumn)
                    val name = cursor.getString(nameColumn) ?: "Фото BadThefAuto"
                    val uri = Uri.withAppendedPath(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, id.toString())
                    photos.add(uri to name)
                }
            }
        } catch (error: Exception) {
            Toast.makeText(this, "Не удалось прочитать фото: " + (error.message ?: "ошибка галереи"), Toast.LENGTH_LONG).show()
            return
        }

        if (photos.isEmpty()) {
            AlertDialog.Builder(this)
                .setTitle("BAD THEF AUTO · ФОТО")
                .setMessage("В альбоме пока нет снимков. Нажми «Фото», чтобы сохранить кадр игровой сцены.")
                .setPositiveButton("ПОНЯТНО", null)
                .show()
            return
        }

        AlertDialog.Builder(this)
            .setTitle("BAD THEF AUTO · ФОТО (${photos.size})")
            .setItems(photos.map { it.second }.toTypedArray()) { _, index ->
                val imageIntent = Intent(Intent.ACTION_VIEW).apply {
                    setDataAndType(photos[index].first, "image/jpeg")
                    addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                }
                try {
                    startActivity(Intent.createChooser(imageIntent, "Открыть фото"))
                } catch (error: Exception) {
                    Toast.makeText(this, "На устройстве нет приложения для просмотра фото", Toast.LENGTH_LONG).show()
                }
            }
            .setNegativeButton("ЗАКРЫТЬ", null)
            .show()
    }

    override fun onPause() {
        if (::title.isInitialized) title.removeCallbacks(hudRefresh)
        synchronized(stopMovementActions) {
            stopMovementActions.toList().forEach { stop -> runCatching { stop() } }
            // Do not retain obsolete touch handlers across Activity pause/resume cycles.
            stopMovementActions.clear()
        }
        // Stop the GL thread first so AI/world updates cannot race the saved snapshot.
        if (::viewport.isInitialized) viewport.onPause()
        if (::renderer.isInitialized) {
            // A malformed or unexpectedly large snapshot must never crash Android's
            // lifecycle callback. Keep the previous valid save if serialization fails.
            runCatching { renderer.save() }
                .onSuccess { snapshot ->
                    getSharedPreferences("unrealmobile", MODE_PRIVATE).edit()
                        .putString("level", snapshot).apply()
                }
                .onFailure { error ->
                    android.util.Log.e("BadThefAuto", "Autosave skipped; previous save was preserved", error)
                }
        }
        super.onPause()
    }

    override fun onResume() {
        super.onResume()
        if (::viewport.isInitialized) viewport.onResume()
        if (::title.isInitialized) title.post(hudRefresh)
    }
}

private data class CityExpansionModel(
    val kind: Int,
    val x: Float,
    val z: Float,
    val mesh: FloatArray,
    val version: Int = 1
)

private data class WorldActor(
    val kind: Int,
    @Volatile var x: Float,
    @Volatile var z: Float,
    var mesh: FloatArray? = null,
    @Volatile var paint: Int = 0,
    @Volatile var style: Int = 0
) {
    // Cache horizontal mesh bounds once so collision checks stay cheap on mobile.
    val collisionHalfExtents: Pair<Float, Float> by lazy(LazyThreadSafetyMode.NONE) {
        val vertices = mesh ?: return@lazy 0f to 0f
        var halfWidth = 0f
        var halfDepth = 0f
        for (index in vertices.indices step 3) {
            halfWidth = maxOf(halfWidth, kotlin.math.abs(vertices[index]))
            halfDepth = maxOf(halfDepth, kotlin.math.abs(vertices[index + 2]))
        }
        halfWidth to halfDepth
    }
    // Compound bank pieces keep their own exact local bounds; a single merged AABB
    // around several separated wall sections would incorrectly seal the whole lobby.
    val collisionBounds: FloatArray? by lazy(LazyThreadSafetyMode.NONE) {
        val vertices = mesh ?: return@lazy null
        if (vertices.size < 3 || vertices.size % 3 != 0) return@lazy null
        var minX = Float.POSITIVE_INFINITY
        var maxX = Float.NEGATIVE_INFINITY
        var minZ = Float.POSITIVE_INFINITY
        var maxZ = Float.NEGATIVE_INFINITY
        for (index in vertices.indices step 3) {
            minX = minOf(minX, vertices[index])
            maxX = maxOf(maxX, vertices[index])
            minZ = minOf(minZ, vertices[index + 2])
            maxZ = maxOf(maxZ, vertices[index + 2])
        }
        floatArrayOf(minX, maxX, minZ, maxZ)
    }
}

private class WorldRenderer(private val assetManager: AssetManager) : GLSurfaceView.Renderer {
    private val actors = mutableListOf<WorldActor>()
    private var cityExpansionModels: List<CityExpansionModel> = emptyList()
    private var cityExpansionVersion = 0
    // Reusable primitive-backed actor snapshot for traffic and pedestrian updates.
    // Capacity grows only when the world gains more actors; normal frames allocate nothing here.
    private var actorFrameActors = arrayOfNulls<WorldActor>(16)
    private var actorFrameX = FloatArray(16)
    private var actorFrameZ = FloatArray(16)
    private var actorFrameCount = 0
    // GL-thread render snapshot; the backing array is reused instead of copying a List every frame.
    private var renderActorSnapshot = arrayOfNulls<WorldActor>(16)
    private var renderActorSnapshotCount = 0
    private var renderSnapshotPlayerX = 0f
    private var renderSnapshotPlayerZ = 0f
    private val renderGridColor = floatArrayOf(0.20f, 0.25f, 0.32f, 1f)
    private val trafficLightHousingColor = floatArrayOf(0.045f, 0.052f, 0.060f, 1f)
    private val trafficLightBulbColors = arrayOf(
        floatArrayOf(1.0f, 0.10f, 0.07f, 1f),
        floatArrayOf(1.0f, 0.62f, 0.08f, 1f),
        floatArrayOf(0.12f, 0.92f, 0.28f, 1f)
    )
    private val trafficLightDimBulbColors = arrayOf(
        floatArrayOf(0.23f, 0.055f, 0.045f, 1f),
        floatArrayOf(0.24f, 0.15f, 0.035f, 1f),
        floatArrayOf(0.035f, 0.22f, 0.075f, 1f)
    )
    private val vehicleRubberColor = floatArrayOf(0.035f, 0.04f, 0.045f, 1f)
    private val vehicleGlassColor = floatArrayOf(0.10f, 0.24f, 0.31f, 1f)
    private val vehicleLampColor = floatArrayOf(1f, 0.88f, 0.54f, 1f)
    private val vehicleTailLampColor = floatArrayOf(0.82f, 0.055f, 0.045f, 1f)
    private val policeRedBeaconColor = floatArrayOf(1f, 0.08f, 0.06f, 1f)
    private val policeBlueBeaconColor = floatArrayOf(0.08f, 0.28f, 1f, 1f)
    private val playerVehicleGlassColor = floatArrayOf(0.20f, 0.48f, 0.58f, 1f)
    private val playerVehicleTireColor = floatArrayOf(0.055f, 0.06f, 0.07f, 1f)
    private val actorDefaultTint = floatArrayOf(0.18f, 0.64f, 0.78f, 1f)
    private val actorSnowTint = floatArrayOf(0.86f, 0.90f, 0.94f, 1f)
    private val actorBuildingTint = floatArrayOf(0.43f, 0.45f, 0.48f, 1f)
    private val actorTintColors = arrayOfNulls<FloatArray>(37).apply {
        this[6] = floatArrayOf(0.70f, 0.66f, 0.56f, 1f)
        this[7] = floatArrayOf(0.38f, 0.23f, 0.15f, 1f)
        this[8] = floatArrayOf(0.25f, 0.68f, 0.78f, 1f)
        this[9] = floatArrayOf(0.25f, 0.43f, 0.35f, 1f)
        this[10] = floatArrayOf(0.86f, 0.66f, 0.51f, 1f)
        this[11] = floatArrayOf(0.14f, 0.27f, 0.43f, 1f)
        this[12] = floatArrayOf(0.58f, 0.62f, 0.67f, 1f)
        this[13] = floatArrayOf(0.94f, 0.83f, 0.55f, 1f)
        this[14] = floatArrayOf(0.12f, 0.14f, 0.17f, 1f)
        this[15] = floatArrayOf(0.62f, 0.64f, 0.66f, 1f)
        this[16] = floatArrayOf(0.94f, 0.88f, 0.62f, 1f)
        this[17] = floatArrayOf(0.26f, 0.34f, 0.46f, 1f)
        this[18] = floatArrayOf(0.34f, 0.72f, 0.84f, 1f)
        this[20] = floatArrayOf(0.16f, 0.48f, 0.27f, 1f)
        this[21] = floatArrayOf(0.32f, 0.20f, 0.12f, 1f)
        this[22] = floatArrayOf(0.10f, 0.24f, 0.76f, 1f)
        this[23] = floatArrayOf(0.75f, 0.68f, 0.52f, 1f)
        this[25] = floatArrayOf(0.16f, 0.88f, 0.40f, 1f)
        this[26] = floatArrayOf(0.95f, 0.64f, 0.12f, 1f)
        this[28] = floatArrayOf(1.0f, 0.12f, 0.48f, 1f) // Paint splatter on Michael's jacket
        this[30] = floatArrayOf(0.055f, 0.065f, 0.075f, 1f) // Dave's pistol
        this[31] = floatArrayOf(0.18f, 0.18f, 0.20f, 1f) // planted charge
        this[32] = floatArrayOf(0.035f, 0.04f, 0.05f, 1f) // Michael's torn mask
        this[33] = floatArrayOf(0.32f, 0.36f, 0.42f, 1f) // North Yankton freight train
        this[35] = floatArrayOf(0.24f, 0.26f, 0.29f, 0.72f) // crash smoke
        this[36] = floatArrayOf(0.72f, 0.34f, 0.16f, 1f) // editor ramp
    }
    private val missionBeaconStemColor = floatArrayOf(1f, 0.66f, 0.12f, 1f)
    private val missionBeaconGlowColor = floatArrayOf(1f, 0.78f, 0.18f, 1f)
    private val missionBeaconBaseColor = floatArrayOf(0.95f, 0.52f, 0.08f, 1f)
    private val tracerColor = floatArrayOf(1f, 0.82f, 0.32f, 1f)
    private val muzzleFlashColor = floatArrayOf(1f, 0.88f, 0.42f, 1f)
    private val impactFlashColor = floatArrayOf(1f, 0.72f, 0.18f, 1f)
    private val humanoidShoeColor = floatArrayOf(0.075f, 0.065f, 0.055f, 1f)
    private val humanoidBeltColor = floatArrayOf(0.105f, 0.095f, 0.085f, 1f)
    private val actorMarkerBlueColor = floatArrayOf(0.16f, 0.48f, 0.82f, 1f)
    private val collectibleGoldColor = floatArrayOf(1f, 0.78f, 0.12f, 1f)
    private val prologueGuardAccessoryColor = floatArrayOf(0.035f, 0.065f, 0.14f, 1f)
    private val humanoidBeltBuckleColor = floatArrayOf(0.62f, 0.49f, 0.22f, 1f)
    private val playerWeaponColor = floatArrayOf(0.055f, 0.065f, 0.075f, 1f)
    @Volatile var playing = false
        private set
    @Volatile private var showGrid = true
    @Volatile private var bright = true
    @Volatile private var angleX = -25f
    @Volatile private var angleY = 25f
    private var lastX = 0f
    private var lastY = 0f
    private var dragging = false
    private var playerX = 0f
    private var playerZ = 1.8f
    private var score = 0
    @Volatile private var cityWorld = false
    @Volatile private var driving = false
    @Volatile private var drivingVehicle: WorldActor? = null
    private var coinTarget = 0
    private var health = 100
    private var wantedLevel = 0
    private var lastAiUpdateNanos = 0L
    private var lastPoliceImpactNanos = 0L
    private var lastEnemyContactNanos = 0L
    private var lastProloguePoliceShotNanos = 0L
    private var wantedEscapeStartNanos = 0L
    private var medkitInventory = 0
    @Volatile private var sprinting = false
    @Volatile private var covering = false
    @Volatile private var missionStage = 0
    @Volatile private var prologueStage = 0
    @Volatile private var prologueComplete = false
    private var chargePlaced = false
    private var trevorReturning = false
    private var ambushStartNanos = 0L
    private var ambushResolved = false
    @Volatile private var selectedHero = 0 // The campaign opens with Michael.
    @Volatile private var lastPlayerMoveNanos = 0L
    private var lastPlayerDirectionX = 0f
    private var lastPlayerDirectionZ = 0f
    @Volatile private var lastShotNanos = 0L
    @Volatile private var lastShotX = 0f
    @Volatile private var lastShotZ = 0f
    @Volatile private var lastShotStartX = 0f
    @Volatile private var lastShotStartZ = 0f
    private var lastWeaponFireNanos = 0L
    private var magazineAmmo = 12
    private var reserveAmmo = 60
    private var cash = 300
    private val meshBuffers = java.util.IdentityHashMap<FloatArray, FloatBuffer>()
    private val combinedMatrix = FloatArray(16)
    private val shadedColor = FloatArray(4)
    private val characterShirts = arrayOf(
        floatArrayOf(0.10f, 0.52f, 0.62f, 1f),
        floatArrayOf(0.16f, 0.34f, 0.72f, 1f),
        floatArrayOf(0.58f, 0.22f, 0.34f, 1f),
        floatArrayOf(0.78f, 0.48f, 0.12f, 1f),
        floatArrayOf(0.12f, 0.58f, 0.32f, 1f),
        floatArrayOf(0.72f, 0.12f, 0.12f, 1f),
        floatArrayOf(0.16f, 0.22f, 0.30f, 1f), // Michael: dark casual jacket
        floatArrayOf(0.70f, 0.66f, 0.56f, 1f), // Trevor: worn pale shirt
        floatArrayOf(0.10f, 0.38f, 0.22f, 1f), // Franklin: green streetwear
        floatArrayOf(0.55f, 0.34f, 0.18f, 1f), // Brad: muted workwear
        floatArrayOf(0.30f, 0.12f, 0.34f, 1f), // Lamar: purple streetwear
        floatArrayOf(0.07f, 0.12f, 0.24f, 1f)  // North Yankton police uniform
    )
    private val characterPants = arrayOf(
        floatArrayOf(0.12f, 0.16f, 0.23f, 1f),
        floatArrayOf(0.25f, 0.23f, 0.20f, 1f),
        floatArrayOf(0.16f, 0.24f, 0.28f, 1f),
        floatArrayOf(0.08f, 0.10f, 0.15f, 1f),
        floatArrayOf(0.18f, 0.20f, 0.24f, 1f),
        floatArrayOf(0.10f, 0.14f, 0.18f, 1f)
    )
    private val characterSkins = arrayOf(
        floatArrayOf(0.78f, 0.57f, 0.43f, 1f),
        floatArrayOf(0.78f, 0.57f, 0.43f, 1f),
        floatArrayOf(0.78f, 0.57f, 0.43f, 1f),
        floatArrayOf(0.78f, 0.57f, 0.43f, 1f),
        floatArrayOf(0.78f, 0.57f, 0.43f, 1f),
        floatArrayOf(0.78f, 0.57f, 0.43f, 1f),
        floatArrayOf(0.80f, 0.61f, 0.48f, 1f), // Michael
        floatArrayOf(0.78f, 0.65f, 0.55f, 1f), // Trevor
        floatArrayOf(0.43f, 0.27f, 0.19f, 1f), // Franklin
        floatArrayOf(0.82f, 0.69f, 0.57f, 1f), // Brad
        floatArrayOf(0.38f, 0.23f, 0.16f, 1f), // Lamar
        floatArrayOf(0.80f, 0.61f, 0.48f, 1f)  // Police officer skin
    )
    private val characterHair = arrayOf(
        floatArrayOf(0.10f, 0.075f, 0.055f, 1f),
        floatArrayOf(0.28f, 0.16f, 0.08f, 1f),
        floatArrayOf(0.43f, 0.34f, 0.22f, 1f),
        floatArrayOf(0.055f, 0.05f, 0.045f, 1f)
    )
    private val characterEyes = floatArrayOf(0.055f, 0.045f, 0.04f, 1f)
    private val characterMouth = floatArrayOf(0.34f, 0.12f, 0.11f, 1f)
    private val characterShoes = floatArrayOf(0.055f, 0.06f, 0.07f, 1f)
    private val carPaintColors = arrayOf(
        floatArrayOf(0.86f, 0.18f, 0.13f, 1f),
        floatArrayOf(0.12f, 0.36f, 0.88f, 1f),
        floatArrayOf(0.95f, 0.68f, 0.12f, 1f),
        floatArrayOf(0.12f, 0.14f, 0.18f, 1f),
        floatArrayOf(0.12f, 0.62f, 0.28f, 1f)
    )
    private var program = 0
    @Volatile private var graphicsError: String? = null
    private var positionHandle = 0
    private var mvpHandle = 0
    private var colorHandle = 0
    private var cityTextureSamplerHandle = -1
    private var cityTextureEnabledHandle = -1
    private var cityTextureMaterialHandle = -1
    private var cityMaterialTextureId = 0
    @Volatile private var cityTextureError: String? = null
    private lateinit var cube: FloatBuffer
    private lateinit var sphere: FloatBuffer
    private lateinit var grid: FloatBuffer
    private val projection = FloatArray(16)
    private val view = FloatArray(16)
    private val vp = FloatArray(16)
    private val model = FloatArray(16)
    private val itemMatrix = FloatArray(16)
    private val mvp = FloatArray(16)

    init {
        resetLevelData()
    }

    // Capture positions before moving a group so decisions do not depend on actor-list order.
    // The backing arrays are reused between frames to avoid per-frame lists and Triple objects.
    private fun captureActorFrame(kind: Int): Int {
        if (actorFrameActors.size < actors.size) {
            val capacity = maxOf(actors.size, actorFrameActors.size * 2)
            actorFrameActors = actorFrameActors.copyOf(capacity)
            actorFrameX = actorFrameX.copyOf(capacity)
            actorFrameZ = actorFrameZ.copyOf(capacity)
        }
        var count = 0
        for (actor in actors) {
            if (actor.kind == kind) {
                actorFrameActors[count] = actor
                actorFrameX[count] = actor.x
                actorFrameZ[count] = actor.z
                count++
            }
        }
        for (index in count until actorFrameCount) actorFrameActors[index] = null
        actorFrameCount = count
        return count
    }

    @Synchronized
    private fun resetLevelData() {
        cityWorld = false
        actors.clear()
        actors.add(WorldActor(1, -1.35f, 0.25f))
        actors.add(WorldActor(1, 1.35f, -0.8f))
        actors.add(WorldActor(2, -2.0f, -1.7f))
        actors.add(WorldActor(2, 0.0f, -2.3f))
        actors.add(WorldActor(2, 2.0f, 1.7f))
        actors.add(WorldActor(3, 1.8f, -2.1f, style = 5))
        playerX = 0f
        playerZ = 1.8f
        score = 0
        medkitInventory = 0
        sprinting = false
        missionStage = 0
        prologueStage = 0
        prologueComplete = false
        chargePlaced = false
        trevorReturning = false
        ambushStartNanos = 0L
        ambushResolved = false
        selectedHero = 0
        cash = 300
        magazineAmmo = 12
        reserveAmmo = 60
        // A fresh level must not inherit transient combat state from the previous scene.
        lastWeaponFireNanos = 0L
        lastShotNanos = 0L
        lastShotStartX = 0f
        lastShotStartZ = 0f
        lastShotX = 0f
        lastShotZ = 0f
        lastPlayerMoveNanos = 0L
        lastPlayerDirectionX = 0f
        lastPlayerDirectionZ = 0f
        lastProloguePoliceShotNanos = 0L
        wantedEscapeStartNanos = 0L
        covering = false
        // Restore a predictable editor view instead of carrying over the previous session.
        showGrid = true
        bright = true
        angleX = -25f
        angleY = 25f
        synchronized(meshBuffers) { meshBuffers.clear() }
        driving = false
        drivingVehicle = null
        health = 100
        wantedLevel = 0
        lastAiUpdateNanos = 0L
        lastPoliceImpactNanos = 0L
        lastEnemyContactNanos = 0L
        coinTarget = 3
        playing = false
    }

    @Synchronized
    fun newLevel() {
        resetLevelData()
    }

    @Synchronized
    fun addActor(kind: Int) {
        if (actors.size >= MAX_WORLD_ACTORS) return
        val n = actors.size
        val x = (((n * 2) % 7) - 3) * 0.72f
        val z = (((n * 3) % 7) - 3) * 0.62f
        if (kind == 36) {
            actors.add(WorldActor(36, x, z, rampVertices()))
        } else {
            actors.add(WorldActor(kind.coerceIn(1, 3), x, z))
        }
        if (kind == 2) coinTarget++
    }

    private fun rampVertices(): FloatArray = floatArrayOf(
        // Bottom face
        -1.0f,-0.55f,-0.8f, 1.0f,-0.55f,0.8f, 1.0f,-0.55f,-0.8f,
        -1.0f,-0.55f,-0.8f, -1.0f,-0.55f,0.8f, 1.0f,-0.55f,0.8f,
        // Sloped driving surface
        -1.0f,-0.55f,0.8f, 1.0f,0.55f,0.8f, 1.0f,-0.55f,-0.8f,
        -1.0f,-0.55f,0.8f, -1.0f,0.55f,0.8f, 1.0f,0.55f,0.8f,
        // Rear face
        -1.0f,-0.55f,-0.8f, 1.0f,-0.55f,-0.8f, 1.0f,0.55f,0.8f,
        -1.0f,-0.55f,-0.8f, 1.0f,0.55f,0.8f, -1.0f,0.55f,0.8f,
        // Left and right sides
        -1.0f,-0.55f,-0.8f, -1.0f,0.55f,0.8f, -1.0f,-0.55f,0.8f,
        1.0f,-0.55f,-0.8f, 1.0f,-0.55f,0.8f, 1.0f,0.55f,0.8f
    )

    private fun bankBox(cx: Float, cy: Float, cz: Float, sx: Float, sy: Float, sz: Float): FloatArray {
        val unit = cubeVertices()
        return FloatArray(unit.size) { index ->
            when (index % 3) {
                0 -> cx + unit[index] * sx
                1 -> cy + unit[index] * sy
                else -> cz + unit[index] * sz
            }
        }
    }

    private fun bankSphere(cx: Float, cy: Float, cz: Float, sx: Float, sy: Float, sz: Float): FloatArray {
        val unit = sphereVertices(8, 12)
        return FloatArray(unit.size) { index ->
            when (index % 3) {
                0 -> cx + unit[index] * sx
                1 -> cy + unit[index] * sy
                else -> cz + unit[index] * sz
            }
        }
    }

    private fun pineCone(baseY: Float, height: Float, radius: Float, sides: Int = 10): FloatArray {
        val vertices = ArrayList<Float>(sides * 9)
        for (i in 0 until sides) {
            val a1 = i * Math.PI * 2.0 / sides
            val a2 = (i + 1) * Math.PI * 2.0 / sides
            val x1 = cos(a1).toFloat() * radius
            val z1 = sin(a1).toFloat() * radius
            val x2 = cos(a2).toFloat() * radius
            val z2 = sin(a2).toFloat() * radius
            // One solid low-poly face per segment; the open base is hidden by the next tier.
            vertices.add(x1); vertices.add(baseY); vertices.add(z1)
            vertices.add(x2); vertices.add(baseY); vertices.add(z2)
            vertices.add(0f); vertices.add(baseY + height); vertices.add(0f)
        }
        return vertices.toFloatArray()
    }

    private fun bankPart(kind: Int, vararg pieces: FloatArray) {
        // Keep collision-critical bank geometry as individual boxes. Combining
        // separated walls into one mesh would produce a solid rectangular AABB.
        if (kind in setOf(6, 7, 8, 11, 12)) {
            pieces.forEach { piece -> actors.add(WorldActor(kind, 0f, 0f, piece)) }
            return
        }
        val merged = ArrayList<Float>(pieces.sumOf { it.size })
        pieces.forEach { piece -> piece.forEach { merged.add(it) } }
        actors.add(WorldActor(kind, 0f, 0f, merged.toFloatArray()))
    }

    @Synchronized
    fun buildBankKit() {
        cityWorld = false
        driving = false
        actors.clear()
        synchronized(meshBuffers) { meshBuffers.clear() }
        // Floor, open-front lobby walls and entrance pillars.
        bankPart(5, bankBox(0f, -0.66f, 0f, 3.9f, 0.08f, 4.05f))
        bankPart(6,
            bankBox(-3.72f, 0.05f, 0f, 0.12f, 0.8f, 4.0f),
            bankBox(3.72f, 0.05f, 0f, 0.12f, 0.8f, 4.0f),
            bankBox(0f, 0.05f, -3.78f, 3.72f, 0.8f, 0.12f),
            bankBox(-3.72f, 0.05f, 3.65f, 0.12f, 0.8f, 0.3f),
            bankBox(3.72f, 0.05f, 3.65f, 0.12f, 0.8f, 0.3f),
            bankBox(0f, 0.82f, -3.78f, 3.72f, 0.08f, 0.12f)
        )
        // Reception counters, teller desks, waiting benches and ATM housings.
        bankPart(7,
            bankBox(-1.25f, -0.25f, -1.38f, 1.2f, 0.32f, 0.42f),
            bankBox(1.25f, -0.25f, -1.38f, 1.2f, 0.32f, 0.42f),
            bankBox(-1.25f, -0.48f, -2.05f, 0.85f, 0.12f, 0.35f),
            bankBox(1.25f, -0.48f, -2.05f, 0.85f, 0.12f, 0.35f),
            bankBox(-2.2f, -0.47f, 2.25f, 0.9f, 0.18f, 0.28f),
            bankBox(2.2f, -0.47f, 2.25f, 0.9f, 0.18f, 0.28f),
            bankBox(-3.25f, -0.15f, 1.25f, 0.28f, 0.62f, 0.38f),
            bankBox(3.25f, -0.15f, 1.25f, 0.28f, 0.62f, 0.38f)
        )
        // Reinforced teller glass and service-window dividers.
        bankPart(8,
            bankBox(-1.25f, 0.32f, -1.38f, 1.15f, 0.48f, 0.045f),
            bankBox(1.25f, 0.32f, -1.38f, 1.15f, 0.48f, 0.045f),
            bankBox(0f, 0.35f, -1.38f, 0.06f, 0.55f, 0.08f)
        )
        // Three hostages: body, raised arms and heads.
        bankPart(9,
            bankBox(-1.65f, -0.18f, 0.75f, 0.24f, 0.5f, 0.18f),
            bankBox(-1.65f, -0.48f, 0.75f, 0.11f, 0.22f, 0.12f),
            bankBox(-1.9f, 0.12f, 0.75f, 0.12f, 0.34f, 0.12f),
            bankBox(-1.4f, 0.12f, 0.75f, 0.12f, 0.34f, 0.12f),
            bankBox(0f, -0.18f, 1.05f, 0.24f, 0.5f, 0.18f),
            bankBox(0f, -0.48f, 1.05f, 0.11f, 0.22f, 0.12f),
            bankBox(-0.25f, 0.12f, 1.05f, 0.12f, 0.34f, 0.12f),
            bankBox(0.25f, 0.12f, 1.05f, 0.12f, 0.34f, 0.12f),
            bankBox(1.65f, -0.18f, 0.75f, 0.24f, 0.5f, 0.18f),
            bankBox(1.65f, -0.48f, 0.75f, 0.11f, 0.22f, 0.12f),
            bankBox(1.4f, 0.12f, 0.75f, 0.12f, 0.34f, 0.12f),
            bankBox(1.9f, 0.12f, 0.75f, 0.12f, 0.34f, 0.12f)
        )
        bankPart(10,
            bankSphere(-1.65f, 0.36f, 0.75f, 0.17f, 0.18f, 0.17f),
            bankSphere(0f, 0.36f, 1.05f, 0.17f, 0.18f, 0.17f),
            bankSphere(1.65f, 0.36f, 0.75f, 0.17f, 0.18f, 0.17f)
        )
        // Security guard at the service side.
        bankPart(11,
            bankBox(2.55f, -0.2f, -0.65f, 0.26f, 0.56f, 0.2f),
            bankBox(2.3f, -0.18f, -0.65f, 0.12f, 0.42f, 0.12f),
            bankBox(2.8f, -0.18f, -0.65f, 0.12f, 0.42f, 0.12f),
            bankBox(2.45f, -0.49f, -0.65f, 0.12f, 0.24f, 0.13f),
            bankBox(2.65f, -0.49f, -0.65f, 0.12f, 0.24f, 0.13f)
        )
        bankPart(10, bankSphere(2.55f, 0.28f, -0.65f, 0.17f, 0.18f, 0.17f))
        // Vault frame, heavy door, handle and ceiling lights.
        bankPart(12,
            bankBox(0f, 0.08f, -3.55f, 1.15f, 0.9f, 0.18f),
            bankBox(0f, 0.08f, -3.32f, 0.88f, 0.7f, 0.12f),
            bankBox(0.55f, 0.08f, -3.20f, 0.08f, 0.18f, 0.08f)
        )
        bankPart(13,
            bankBox(-2.1f, 0.72f, 0f, 0.8f, 0.035f, 0.22f),
            bankBox(0f, 0.72f, 0f, 0.8f, 0.035f, 0.22f),
            bankBox(2.1f, 0.72f, 0f, 0.8f, 0.035f, 0.22f)
        )
        playerX = 0f
        playerZ = 2.65f
        score = 0
        coinTarget = 0
        playing = false
        showGrid = false
        angleX = -28f
        angleY = 18f
    }

    private fun mergeCityMeshes(vararg pieces: FloatArray): FloatArray {
        val merged = ArrayList<Float>(pieces.sumOf { it.size })
        pieces.forEach { piece -> piece.forEach { merged.add(it) } }
        return merged.toFloatArray()
    }

    private fun addCityBuilding(x: Float, z: Float, width: Float, depth: Float, height: Float) {
        actors.add(WorldActor(17, x, z, bankBox(0f, -0.62f + height * 0.45f, 0f, width, height, depth)))
        val windows = ArrayList<FloatArray>()
        for (level in 0..3) {
            val y = -0.62f + height * (0.18f + level * 0.19f)
            for (column in -1..1) {
                val wx = column * width * 0.22f
                val wz = column * depth * 0.22f
                // Front and rear window bays.
                windows.add(bankBox(wx, y, depth * 0.40f, 0.16f, 0.16f, 0.035f))
                windows.add(bankBox(wx, y, -depth * 0.40f, 0.16f, 0.16f, 0.035f))
                // Side-facing windows add depth when the player circles a block.
                windows.add(bankBox(width * 0.48f, y, wz, 0.035f, 0.16f, 0.16f))
                windows.add(bankBox(-width * 0.48f, y, wz, 0.035f, 0.16f, 0.16f))
            }
        }
        // Recessed entrance, glass door and a small canopy.
        windows.add(bankBox(0f, -0.37f, depth * 0.505f, 0.34f, 0.38f, 0.035f))
        actors.add(WorldActor(18, x, z, mergeCityMeshes(*windows.toTypedArray())))
        // Roof cornice and lower facade plinth break up the plain box silhouette.
        val trim = mergeCityMeshes(
            bankBox(0f, -0.62f + height * 0.94f, 0f, width + 0.16f, 0.09f, depth + 0.16f),
            bankBox(0f, -0.59f, 0f, width + 0.10f, 0.08f, depth + 0.10f),
            bankBox(0f, -0.62f + height * 0.22f, depth * 0.53f, 0.62f, 0.07f, 0.16f)
        )
        actors.add(WorldActor(17, x, z, trim))

        // Selected buildings get a readable street-level storefront instead of a blank wall.
        if (((x * 10f).toInt() * 2 + (z * 10f).toInt() * 3) % 5 == 0) {
            val displayGlass = mergeCityMeshes(
                bankBox(-width * 0.22f, -0.34f, depth * 0.53f, width * 0.14f, 0.20f, 0.045f),
                bankBox(width * 0.22f, -0.34f, depth * 0.53f, width * 0.14f, 0.20f, 0.045f)
            )
            actors.add(WorldActor(18, x, z, displayGlass))
            val shopCanopy = mergeCityMeshes(
                bankBox(0f, -0.06f, depth * 0.59f, width * 0.43f, 0.055f, 0.15f),
                bankBox(0f, 0.17f, depth * 0.54f, width * 0.34f, 0.075f, 0.055f)
            )
            actors.add(WorldActor(26, x, z, shopCanopy))
            actors.add(WorldActor(13, x, z,
                bankBox(0f, 0.17f, depth * 0.585f, width * 0.24f, 0.018f, 0.025f)))
        }
    }

    private fun addCityCar(x: Float, z: Float) {
        val car = mergeCityMeshes(
            bankBox(0f, -0.36f, 0f, 0.76f, 0.32f, 1.25f),
            bankBox(0f, -0.08f, -0.12f, 0.43f, 0.28f, 0.62f)
        )
        actors.add(WorldActor(19, x, z, car))
    }

    private fun addPoliceCar(x: Float, z: Float) {
        val car = mergeCityMeshes(
            bankBox(0f, -0.36f, 0f, 0.82f, 0.32f, 1.32f),
            bankBox(0f, -0.08f, -0.12f, 0.46f, 0.28f, 0.66f),
            bankBox(0f, 0.12f, -0.12f, 0.44f, 0.06f, 0.18f)
        )
        actors.add(WorldActor(22, x, z, car))
    }

    private fun addCivilian(x: Float, z: Float, outfit: Float) {
        actors.add(WorldActor(23, x, z, style = outfit.toInt().coerceIn(0, 4)))
    }

    private fun addHealthPickup(x: Float, z: Float) {
        val kit = mergeCityMeshes(
            bankBox(0f, -0.34f, 0f, 0.42f, 0.24f, 0.42f),
            bankBox(0f, -0.12f, 0f, 0.12f, 0.035f, 0.30f),
            bankBox(0f, -0.12f, 0f, 0.30f, 0.035f, 0.12f)
        )
        actors.add(WorldActor(25, x, z, kit))
    }

    private fun addGarageStation(x: Float, z: Float) {
        val station = mergeCityMeshes(
            bankBox(0f, -0.40f, 0f, 1.10f, 0.18f, 0.90f),
            bankBox(0f, -0.04f, 0f, 0.88f, 0.40f, 0.12f),
            bankBox(-0.43f, -0.04f, 0f, 0.12f, 0.40f, 0.80f),
            bankBox(0.43f, -0.04f, 0f, 0.12f, 0.40f, 0.80f),
            bankBox(0f, 0.18f, 0f, 0.72f, 0.08f, 0.12f)
        )
        // Style 1 reserves this interaction object for the mission garage;
        // shop awnings also use kind 26 but must never trigger the garage objective.
        actors.add(WorldActor(26, x, z, station, style = 1))
    }

    private fun addStreetLamp(x: Float, z: Float) {
        val darkMetal = mergeCityMeshes(
            bankBox(0f, 0.36f, 0f, 0.055f, 1.0f, 0.055f),
            bankBox(0.32f, 1.20f, 0f, 0.40f, 0.055f, 0.055f),
            bankBox(0.68f, 1.08f, 0f, 0.085f, 0.14f, 0.085f)
        )
        actors.add(WorldActor(30, x, z, darkMetal))
        actors.add(WorldActor(13, x, z,
            bankSphere(0.68f, 0.99f, 0f, 0.16f, 0.10f, 0.16f)))
    }

    // Traffic signals share the nearby street-lamp support to keep the intersection readable
    // without adding extra collision objects or unnecessary draw calls.
    private fun addTrafficSignal(x: Float, z: Float, axis: Int) {
        actors.add(WorldActor(37, x, z, style = axis.coerceIn(0, 1)))
    }

    private fun addStreetBench(x: Float, z: Float) {
        val bench = mergeCityMeshes(
            bankBox(0f, -0.22f, 0f, 0.72f, 0.075f, 0.24f),
            bankBox(0f, 0.04f, -0.095f, 0.72f, 0.24f, 0.075f),
            bankBox(-0.27f, -0.40f, 0f, 0.055f, 0.30f, 0.055f),
            bankBox(0.27f, -0.40f, 0f, 0.055f, 0.30f, 0.055f)
        )
        actors.add(WorldActor(17, x, z, bench))
    }

    private fun addStreetPlanter(x: Float, z: Float) {
        val planter = mergeCityMeshes(
            bankBox(0f, -0.42f, 0f, 0.52f, 0.20f, 0.52f),
            bankBox(0f, -0.29f, 0f, 0.56f, 0.045f, 0.56f)
        )
        actors.add(WorldActor(21, x, z, planter))
        actors.add(WorldActor(20, x, z,
            bankSphere(0f, 0.02f, 0f, 0.30f, 0.34f, 0.30f)))
    }

    @Synchronized
    fun buildNorthYanktonPrologue() {
        cityWorld = true
        actors.clear()
        synchronized(meshBuffers) { meshBuffers.clear() }
        driving = false
        drivingVehicle = null
        missionStage = 0
        prologueStage = 0
        prologueComplete = false
        chargePlaced = false
        trevorReturning = false
        ambushStartNanos = 0L
        ambushResolved = false
        selectedHero = 0
        cash = 300
        health = 100
        wantedLevel = 0
        medkitInventory = 0
        sprinting = false
        covering = false
        magazineAmmo = 12
        reserveAmmo = 60
        lastWeaponFireNanos = 0L
        lastShotNanos = 0L
        lastPlayerMoveNanos = 0L
        lastPlayerDirectionX = 0f
        lastPlayerDirectionZ = 0f
        lastAiUpdateNanos = 0L
        lastPoliceImpactNanos = 0L
        lastEnemyContactNanos = 0L
        lastProloguePoliceShotNanos = 0L
        wantedEscapeStartNanos = 0L

        // Snow-covered streets and the Ludendorff bank lobby.
        bankPart(5, bankBox(0f, -0.66f, 0f, 36f, 0.08f, 36f))
        bankPart(14,
            bankBox(0f, -0.57f, 7.0f, 5.2f, 0.04f, 29f),
            bankBox(0f, -0.57f, -12.0f, 5.2f, 0.04f, 8f))
        bankPart(15,
            bankBox(-2.2f, -0.53f, 7.0f, 0.05f, 0.025f, 28f),
            bankBox(2.2f, -0.53f, 7.0f, 0.05f, 0.025f, 28f))
        bankPart(6,
            bankBox(-4.0f, 0.10f, -2.0f, 0.14f, 1.0f, 9.0f),
            bankBox(4.0f, 0.10f, -2.0f, 0.14f, 1.0f, 9.0f),
            bankBox(0f, 0.10f, -6.45f, 8.0f, 1.0f, 0.14f),
            bankBox(-2.8f, 0.10f, 2.45f, 2.4f, 1.0f, 0.14f),
            bankBox(2.8f, 0.10f, 2.45f, 2.4f, 1.0f, 0.14f))
        bankPart(7,
            bankBox(-1.9f, -0.23f, -1.15f, 1.15f, 0.30f, 0.44f),
            bankBox(1.9f, -0.23f, -1.15f, 1.15f, 0.30f, 0.44f),
            bankBox(0f, -0.44f, -2.1f, 3.2f, 0.12f, 0.32f))
        bankPart(8,
            bankBox(-1.9f, 0.32f, -1.15f, 1.08f, 0.43f, 0.04f),
            bankBox(1.9f, 0.32f, -1.15f, 1.08f, 0.43f, 0.04f))
        bankPart(9,
            bankBox(-2.1f, -0.16f, 0.25f, 0.22f, 0.48f, 0.16f),
            bankBox(-2.1f, 0.14f, 0.25f, 0.10f, 0.30f, 0.10f),
            bankBox(0f, -0.16f, 0.55f, 0.22f, 0.48f, 0.16f),
            bankBox(0f, 0.14f, 0.55f, 0.10f, 0.30f, 0.10f),
            bankBox(2.1f, -0.16f, 0.25f, 0.22f, 0.48f, 0.16f),
            bankBox(2.1f, 0.14f, 0.25f, 0.10f, 0.30f, 0.10f))
        bankPart(10,
            bankSphere(-2.1f, 0.37f, 0.25f, 0.16f, 0.17f, 0.16f),
            bankSphere(0f, 0.37f, 0.55f, 0.16f, 0.17f, 0.16f),
            bankSphere(2.1f, 0.37f, 0.25f, 0.16f, 0.17f, 0.16f))
        bankPart(11,
            bankBox(2.8f, -0.18f, -2.0f, 0.24f, 0.52f, 0.18f),
            bankBox(2.55f, -0.15f, -2.0f, 0.10f, 0.38f, 0.10f),
            bankBox(3.05f, -0.15f, -2.0f, 0.10f, 0.38f, 0.10f))
        bankPart(10, bankSphere(2.8f, 0.30f, -2.0f, 0.16f, 0.17f, 0.16f))
        bankPart(12,
            bankBox(0f, 0.08f, -5.95f, 1.25f, 0.88f, 0.20f),
            bankBox(0f, 0.08f, -5.68f, 0.96f, 0.70f, 0.12f),
            bankBox(0.58f, 0.08f, -5.53f, 0.08f, 0.18f, 0.08f))
        bankPart(13,
            bankBox(-2.0f, 0.75f, -1.0f, 0.65f, 0.04f, 0.18f),
            bankBox(0f, 0.75f, -1.0f, 0.65f, 0.04f, 0.18f),
            bankBox(2.0f, 0.75f, -1.0f, 0.65f, 0.04f, 0.18f))

        // Layered low-poly pines give the snowy street a stronger silhouette.
        // Canopy and snow meshes are shared between instances to keep the mobile draw cost low.
        val pineCanopy = mergeCityMeshes(
            pineCone(-0.30f, 1.12f, 0.78f),
            pineCone(0.20f, 1.08f, 0.61f),
            pineCone(0.68f, 0.96f, 0.44f)
        )
        val pineSnow = mergeCityMeshes(
            bankSphere(-0.38f, 0.25f, 0.12f, 0.20f, 0.09f, 0.17f),
            bankSphere(0.34f, 0.36f, -0.10f, 0.19f, 0.08f, 0.16f),
            bankSphere(-0.18f, 0.78f, -0.15f, 0.15f, 0.07f, 0.13f),
            bankSphere(0.16f, 0.98f, 0.12f, 0.13f, 0.06f, 0.11f)
        )
        for ((pineX, pineZ) in listOf(
            Pair(-9.3f, -12.0f), Pair(-9.3f, 0.0f), Pair(-9.3f, 13.0f),
            Pair(9.3f, -12.0f), Pair(9.3f, 0.0f), Pair(9.3f, 13.0f)
        )) {
            actors.add(WorldActor(21, pineX, pineZ, bankBox(0f, -0.39f, 0f, 0.17f, 0.46f, 0.17f)))
            actors.add(WorldActor(20, pineX, pineZ, pineCanopy))
            actors.add(WorldActor(5, pineX, pineZ, pineSnow))
        }

        // Snowy roadside buildings and a rail crossing beyond the bank.
        bankPart(18,
            bankBox(-11.5f, 0.55f, -5.0f, 3.0f, 1.8f, 3.0f),
            bankBox(11.5f, 0.65f, -5.0f, 3.2f, 2.0f, 3.2f),
            bankBox(-11.5f, 0.50f, 10.0f, 3.0f, 1.7f, 3.0f),
            bankBox(11.5f, 0.50f, 10.0f, 3.0f, 1.7f, 3.0f))
        bankPart(14,
            bankBox(-7.5f, -0.57f, -12.0f, 0.12f, 0.04f, 8.0f),
            bankBox(7.5f, -0.57f, -12.0f, 0.12f, 0.04f, 8.0f))
        bankPart(15,
            bankBox(0f, -0.53f, -12.0f, 15.0f, 0.025f, 0.10f),
            bankBox(0f, -0.53f, -13.1f, 15.0f, 0.025f, 0.10f))
        bankPart(18,
            bankBox(-2.5f, 0.25f, -15.1f, 2.2f, 0.75f, 1.8f),
            bankBox(0f, 0.25f, -15.1f, 2.2f, 0.75f, 1.8f),
            bankBox(2.5f, 0.25f, -15.1f, 2.2f, 0.75f, 1.8f))
        addCityCar(0f, 7.2f)
        actors.last().paint = 3
        addPoliceCar(-5.3f, 11.5f)
        addPoliceCar(5.3f, 11.5f)
        actors.add(WorldActor(27, 1.55f, 0.75f, style = 9))
        actors.add(WorldActor(27, -1.55f, 0.75f, style = 7))

        playerX = 0f
        playerZ = 2.0f
        score = 0
        coinTarget = 3
        medkitInventory = 0
        sprinting = false
        covering = false
        health = 100
        wantedLevel = 0
        lastAiUpdateNanos = 0L
        lastPoliceImpactNanos = 0L
        lastProloguePoliceShotNanos = 0L
        wantedEscapeStartNanos = 0L
        driving = false
        drivingVehicle = null
        playing = true
        showGrid = false
        angleX = -32f
        angleY = 18f
    }

    @Synchronized
    fun setCityExpansionPack(source: String): Boolean {
        if (source.isEmpty() || source.length > 1_500_000) return false
        return runCatching {
            val models = ArrayList<CityExpansionModel>()
            val vertices = ArrayList<FloatArray>()
            var currentKind = 17
            var currentX = 0f
            var currentZ = 0f
            var currentVersion = 1
            var currentMesh = ArrayList<Float>()
            var totalFloats = 0
            fun finishModel() {
                if (currentMesh.isEmpty()) return
                require(currentMesh.size % 3 == 0 && currentMesh.size <= MAX_ACTOR_MESH_FLOATS)
                totalFloats += currentMesh.size
                require(totalFloats <= 300_000 && models.size < 64)
                models.add(CityExpansionModel(currentKind, currentX, currentZ, currentMesh.toFloatArray(), currentVersion))
                currentMesh = ArrayList()
            }
            source.lineSequence().forEach { rawLine ->
                val line = rawLine.trim()
                when {
                    line.startsWith("o ") -> {
                        finishModel()
                        vertices.clear()
                        val fields = line.substring(2).split("|")
                        require(fields.size in 4..5)
                        currentX = fields[1].toFloat()
                        currentZ = fields[2].toFloat()
                        currentKind = fields[3].toInt()
                        currentVersion = if (fields.size == 5) fields[4].toInt() else 1
                        require(currentX.isFinite() && currentZ.isFinite() &&
                            kotlin.math.abs(currentX) <= 40f && kotlin.math.abs(currentZ) <= 40f)
                        require(currentKind in setOf(17, 18, 26))
                        require(currentVersion in 1..4)
                    }
                    line.startsWith("v ") -> {
                        require(vertices.size < 12_000)
                        val parts = line.split(Regex("\\s+"))
                        require(parts.size >= 4)
                        val x = parts[1].toFloat()
                        val y = parts[2].toFloat()
                        val z = parts[3].toFloat()
                        require(x.isFinite() && y.isFinite() && z.isFinite() &&
                            kotlin.math.abs(x) <= 8f && y in -2f..9f && kotlin.math.abs(z) <= 8f)
                        vertices.add(floatArrayOf(x, y, z))
                    }
                    line.startsWith("f ") -> {
                        val indices = line.split(Regex("\\s+")).drop(1).map { token ->
                            val raw = token.substringBefore("/").toInt()
                            val resolved = if (raw > 0) raw - 1 else vertices.size + raw
                            require(resolved in vertices.indices)
                            resolved
                        }
                        require(indices.size in 3..16)
                        for (index in 1 until indices.size - 1) {
                            for (vertexIndex in listOf(indices[0], indices[index], indices[index + 1])) {
                                val vertex = vertices[vertexIndex]
                                currentMesh.add(vertex[0])
                                currentMesh.add(vertex[1])
                                currentMesh.add(vertex[2])
                            }
                        }
                    }
                }
            }
            finishModel()
            require(models.isNotEmpty())
            cityExpansionModels = models
            cityExpansionVersion = 0
            true
        }.getOrElse {
            cityExpansionModels = emptyList()
            false
        }
    }

    private fun applyCityExpansionPack(): Boolean {
        if (cityExpansionModels.isEmpty()) return false
        val pendingModels = cityExpansionModels.filter { it.version > cityExpansionVersion }
        if (pendingModels.isEmpty()) return cityExpansionVersion >= 1
        if (actors.size + pendingModels.size > MAX_WORLD_ACTORS) return false
        val existingFloats = actors.sumOf { it.mesh?.size ?: 0 }
        val addedFloats = pendingModels.sumOf { it.mesh.size }
        if (existingFloats + addedFloats > MAX_TOTAL_MESH_FLOATS) return false
        pendingModels.forEach { model ->
            actors.add(WorldActor(model.kind, model.x, model.z, model.mesh.copyOf()))
        }
        cityExpansionVersion = maxOf(cityExpansionVersion, pendingModels.maxOf { it.version })
        return true
    }

    private fun addCityExpansionRewards(fromVersion: Int, toVersion: Int) {
        if (fromVersion < 1 && toVersion >= 1) {
            for ((pickupX, pickupZ) in listOf(
                Pair(-27f, -24f), Pair(-21f, -28f), Pair(27f, -24f), Pair(21f, -28f),
                Pair(-27f, 24f), Pair(-21f, 28f), Pair(27f, 24f), Pair(21f, 28f)
            )) actors.add(WorldActor(2, pickupX, pickupZ))
            addHealthPickup(-24f, 10.5f)
            addHealthPickup(24f, -10.5f)
            addCityCar(-14f, -22f)
            addCityCar(14f, 22f)
        }
        if (fromVersion < 2 && toVersion >= 2) {
            // New landmarks have small optional rewards and extra parked traffic nearby.
            for ((pickupX, pickupZ) in listOf(
                Pair(0f, 24f), Pair(24f, 0f), Pair(-24f, 0f), Pair(0f, -24f),
                Pair(27f, 27f), Pair(-27f, -27f)
            )) actors.add(WorldActor(2, pickupX, pickupZ))
            addHealthPickup(27f, 7.0f)
            addHealthPickup(-27f, -7f)
            addCityCar(18f, 27f)
            addCityCar(-18f, -27f)
        }
        if (fromVersion < 4 && toVersion >= 4) {
            // New district collectibles are optional cash bonuses and never advance missions.
            for ((pickupX, pickupZ) in listOf(
                Pair(0f, 18.2f), Pair(-24f, 10.5f), Pair(24f, -10.5f)
            )) actors.add(WorldActor(2, pickupX, pickupZ))

            // Give each new landmark a small street scene. These use existing actor
            // factories, so saved games receive the same traffic, pedestrians and lamps
            // exactly once when they migrate to district pack v4.
            addStreetLamp(-3.4f, 20.8f)
            addStreetLamp(3.4f, 20.8f)
            addStreetLamp(-27.5f, 13.2f)
            addStreetLamp(-20.5f, 13.2f)
            addStreetLamp(21.0f, -19.5f)
            addStreetLamp(27.0f, -19.5f)

            addCivilian(-3.45f, 23.8f, 1f)
            addCivilian(3.45f, 23.8f, 3f)
            addCivilian(-27.5f, 12.2f, 2f)
            addCivilian(-20.5f, 12.2f, 4f)
            addCivilian(20.5f, -19.8f, 0f)
            addCivilian(27.5f, -19.8f, 3f)

            // Parked cars stay outside the landmark collision bounds and do not
            // become mission vehicles or alter the wanted level.
            addCityCar(-3.4f, 17.3f)
            addCityCar(-18.2f, 14.2f)
            addCityCar(18.2f, -17.2f)
        }
    }

    @Synchronized
    fun buildCityKit(forNewGame: Boolean = true) {
        cityWorld = true
        actors.clear()
        synchronized(meshBuffers) { meshBuffers.clear() }
        cityExpansionVersion = 0
        drivingVehicle = null
        missionStage = 0
        if (forNewGame) {
            cash = 300
            prologueStage = 0
            prologueComplete = false
            selectedHero = 0
        } else {
            // The Los Santos chapter opens with Franklin; the other protagonists
            // are placed at separate safe locations for real character switching.
            selectedHero = 1
        }
        if (!forNewGame) {
            // Simeon remains available as the next campaign contact after Repossession.
            actors.add(WorldActor(27, -1.55f, 5.05f, style = 12))
        }
        bankPart(5, bankBox(0f, -0.66f, 0f, 64f, 0.08f, 64f))
        // Perimeter avenues connect the original downtown blocks to the new districts.
        bankPart(14,
            bankBox(-18f, -0.575f, 0f, 2.15f, 0.035f, 28f),
            bankBox(18f, -0.575f, 0f, 2.15f, 0.035f, 28f),
            bankBox(0f, -0.575f, -18f, 28f, 0.035f, 2.15f),
            bankBox(0f, -0.575f, 18f, 28f, 0.035f, 2.15f))
        bankPart(15,
            bankBox(-20.35f, -0.54f, 0f, 0.42f, 0.055f, 28f),
            bankBox(20.35f, -0.54f, 0f, 0.42f, 0.055f, 28f),
            bankBox(0f, -0.54f, -20.35f, 28f, 0.055f, 0.42f),
            bankBox(0f, -0.54f, 20.35f, 28f, 0.055f, 0.42f))
        val districtRoadMarks = ArrayList<FloatArray>()
        for (z in -27..27 step 4) {
            districtRoadMarks.add(bankBox(-18f, -0.525f, z.toFloat(), 0.045f, 0.012f, 0.72f))
            districtRoadMarks.add(bankBox(18f, -0.525f, z.toFloat(), 0.045f, 0.012f, 0.72f))
        }
        for (x in -27..27 step 4) {
            districtRoadMarks.add(bankBox(x.toFloat(), -0.525f, -18f, 0.72f, 0.012f, 0.045f))
            districtRoadMarks.add(bankBox(x.toFloat(), -0.525f, 18f, 0.72f, 0.012f, 0.045f))
        }
        bankPart(16, *districtRoadMarks.toTypedArray())
        bankPart(14,
            bankBox(0f, -0.575f, 0f, 2.8f, 0.035f, 17f),
            bankBox(0f, -0.575f, 0f, 17f, 0.035f, 2.8f),
            bankBox(-7.0f, -0.575f, 0f, 1.7f, 0.035f, 17f),
            bankBox(7.0f, -0.575f, 0f, 1.7f, 0.035f, 17f))
        bankPart(15,
            bankBox(-1.75f, -0.54f, 0f, 0.75f, 0.055f, 17f),
            bankBox(1.75f, -0.54f, 0f, 0.75f, 0.055f, 17f),
            bankBox(0f, -0.54f, -1.75f, 17f, 0.055f, 0.75f),
            bankBox(0f, -0.54f, 1.75f, 17f, 0.055f, 0.75f))
        val laneMarks = ArrayList<FloatArray>()
        for (z in -6..6 step 2) laneMarks.add(bankBox(0f, -0.525f, z.toFloat(), 0.055f, 0.012f, 0.62f))
        for (x in -6..6 step 2) laneMarks.add(bankBox(x.toFloat(), -0.525f, 0f, 0.62f, 0.012f, 0.055f))
        // Zebra crossings at the four approaches make the downtown intersection
        // easier to read while moving on the small mobile screen.
        for (crossingZ in listOf(-2.35f, 2.35f)) {
            for (stripeX in -2..2) {
                laneMarks.add(bankBox(stripeX * 0.34f, -0.515f, crossingZ, 0.13f, 0.012f, 0.58f))
            }
        }
        for (crossingX in listOf(-2.35f, 2.35f)) {
            for (stripeZ in -2..2) {
                laneMarks.add(bankBox(crossingX, -0.515f, stripeZ * 0.34f, 0.58f, 0.012f, 0.13f))
            }
        }
        bankPart(14,
            bankBox(-8.8f, -0.575f, 0f, 2.35f, 0.035f, 34f),
            bankBox(8.8f, -0.575f, 0f, 2.35f, 0.035f, 34f),
            bankBox(0f, -0.575f, -8.8f, 34f, 0.035f, 2.35f),
            bankBox(0f, -0.575f, 8.8f, 34f, 0.035f, 2.35f))
        bankPart(15,
            bankBox(-10.25f, -0.54f, 0f, 0.65f, 0.055f, 34f),
            bankBox(10.25f, -0.54f, 0f, 0.65f, 0.055f, 34f),
            bankBox(0f, -0.54f, -10.25f, 34f, 0.055f, 0.65f),
            bankBox(0f, -0.54f, 10.25f, 34f, 0.055f, 0.65f))
        bankPart(16, *laneMarks.toTypedArray())

        addCityBuilding(-4.8f, -4.8f, 2.7f, 2.7f, 3.1f)
        addCityBuilding(4.8f, -4.8f, 2.7f, 2.7f, 2.4f)
        addCityBuilding(-4.8f, 4.8f, 2.7f, 2.7f, 2.7f)
        addCityBuilding(4.8f, 4.8f, 2.7f, 2.7f, 3.4f)
        addCityBuilding(-7.8f, -4.8f, 1.8f, 2.4f, 1.9f)
        addCityBuilding(7.8f, 4.8f, 1.8f, 2.4f, 2.1f)
        addCityBuilding(-13.0f, -4.8f, 2.8f, 3.0f, 2.2f)
        addCityBuilding(13.0f, -4.8f, 2.8f, 3.0f, 3.0f)
        addCityBuilding(-13.0f, 4.8f, 2.8f, 3.0f, 2.6f)
        addCityBuilding(13.0f, 4.8f, 2.8f, 3.0f, 2.0f)
        addCityBuilding(-4.8f, -13.0f, 3.0f, 2.8f, 3.5f)
        addCityBuilding(4.8f, -13.0f, 3.0f, 2.8f, 2.5f)
        addCityBuilding(-4.8f, 13.0f, 3.0f, 2.8f, 2.3f)
        addCityBuilding(4.8f, 13.0f, 3.0f, 2.8f, 3.2f)

        // Warm street lamps frame the downtown junction and help landmarks read at a glance.
        for ((lampX, lampZ) in listOf(
            Pair(-3.55f, -3.55f), Pair(3.55f, -3.55f),
            Pair(-3.55f, 3.55f), Pair(3.55f, 3.55f)
        )) {
            addStreetLamp(lampX, lampZ)
        }

        // Each corner carries a signal head. Axis 0 controls north/south traffic;
        // axis 1 is reserved for the crossing east/west stream.
        for ((signalX, signalZ, axis) in listOf(
            Triple(-3.55f, -3.55f, 0), Triple(3.55f, -3.55f, 1),
            Triple(-3.55f, 3.55f, 1), Triple(3.55f, 3.55f, 0)
        )) {
            addTrafficSignal(signalX, signalZ, axis)
        }

        // Street furniture makes sidewalks feel inhabited without narrowing the roads.
        addStreetBench(-10.9f, -4.8f)
        addStreetBench(10.9f, 4.8f)
        for ((planterX, planterZ) in listOf(
            Pair(-10.9f, 4.8f), Pair(10.9f, -4.8f),
            Pair(-4.8f, -10.9f), Pair(4.8f, 10.9f)
        )) {
            addStreetPlanter(planterX, planterZ)
        }

        addCityCar(-1.82f, -4.2f)
        addCityCar(1.82f, 4.2f)
        addCityCar(-4.2f, 1.82f)
        addCityCar(4.2f, -1.82f)
        addCityCar(-12.0f, 0.9f)
        addCityCar(12.0f, -0.9f)
        addCityCar(-0.9f, 12.0f)
        addCityCar(0.9f, -12.0f)
        val trafficCarMesh = mergeCityMeshes(
            bankBox(0f, -0.36f, 0f, 0.68f, 0.30f, 1.15f),
            bankBox(0f, -0.08f, -0.10f, 0.40f, 0.26f, 0.58f)
        )
        // Two vertical and two horizontal traffic cars use explicit travel directions:
        // 0 = northbound, 1 = southbound, 2 = eastbound, 3 = westbound.
        actors.add(WorldActor(24, -1.05f, -7.0f, trafficCarMesh, style = 0))
        actors.add(WorldActor(24, 1.05f, 7.0f, trafficCarMesh, style = 1))
        actors.add(WorldActor(24, -7.0f, 1.05f, trafficCarMesh, style = 2))
        actors.add(WorldActor(24, 7.0f, -1.05f, trafficCarMesh, style = 3))

        for ((x, z) in listOf(
            Pair(-2.45f, -3.0f), Pair(2.45f, -3.0f),
            Pair(-2.45f, 3.0f), Pair(2.45f, 3.0f)
        )) {
            actors.add(WorldActor(20, x, z, bankSphere(0f, 0.12f, 0f, 0.48f, 0.52f, 0.48f)))
            actors.add(WorldActor(21, x, z, bankBox(0f, -0.34f, 0f, 0.16f, 0.62f, 0.16f)))
        }
        actors.add(WorldActor(2, -2.35f, -5.7f))
        actors.add(WorldActor(2, 2.35f, -5.7f))
        actors.add(WorldActor(2, -2.35f, 5.7f))
        actors.add(WorldActor(2, 2.35f, 5.7f))
        actors.add(WorldActor(2, -11.5f, -8.5f))
        actors.add(WorldActor(2, 11.5f, 8.5f))
        actors.add(WorldActor(2, -8.5f, 12.0f))
        actors.add(WorldActor(2, 8.5f, -12.0f))

        // Medical kits are placed around the outer streets for recovery.
        addHealthPickup(0f, -7.3f)
        addHealthPickup(11.5f, 3.8f)
        addHealthPickup(-11.5f, -3.8f)
        addGarageStation(2.8f, -12.0f)

        // Civilians and street trouble make the block feel inhabited.
        addCivilian(-2.75f, -0.35f, 0f)
        addCivilian(2.75f, 0.35f, 1f)
        addCivilian(-2.55f, 4.15f, 2f)
        addCivilian(2.55f, -4.15f, 3f)
        actors.add(WorldActor(3, -0.95f, 1.25f, style = 5))
        actors.add(WorldActor(3, 1.15f, -1.15f, style = 5))
        addPoliceCar(-1.85f, -6.3f)
        addCivilian(-12.4f, 1.1f, 1f)
        addCivilian(12.4f, -1.1f, 2f)
        addCivilian(1.1f, 12.4f, 3f)
        addCivilian(-1.1f, -12.4f, 4f)

        if (forNewGame) {
            actors.add(WorldActor(27, 1.55f, 5.05f, style = 9))
            actors.add(WorldActor(27, -1.55f, 5.05f, style = 7))
        } else {
            actors.add(WorldActor(27, 1.55f, 5.05f, style = 10))
            actors.add(WorldActor(27, -10.5f, -10.5f, style = 6))
            actors.add(WorldActor(27, 10.5f, 10.5f, style = 7))
        }

        val previousExpansionVersion = cityExpansionVersion
        if (applyCityExpansionPack()) {
            addCityExpansionRewards(previousExpansionVersion, cityExpansionVersion)
        }

        playerX = 0.15f
        playerZ = 5.2f
        score = 0
        medkitInventory = 0
        sprinting = false
        covering = false
        health = 100
        wantedLevel = 0
        magazineAmmo = 12
        reserveAmmo = 60
        lastWeaponFireNanos = 0L
        lastShotNanos = 0L
        lastPlayerMoveNanos = 0L
        lastPlayerDirectionX = 0f
        lastPlayerDirectionZ = 0f
        lastAiUpdateNanos = 0L
        lastPoliceImpactNanos = 0L
        lastEnemyContactNanos = 0L
        lastProloguePoliceShotNanos = 0L
        wantedEscapeStartNanos = 0L
        ambushStartNanos = 0L
        ambushResolved = false
        chargePlaced = false
        trevorReturning = false
        coinTarget = 8
        driving = false
        drivingVehicle = null
        playing = false
        showGrid = false
        angleX = -32f
        angleY = 18f
    }

    @Synchronized
    fun startCityGame() {
        buildNorthYanktonPrologue()
        playing = true
        driving = false
        health = 100
        wantedLevel = 0
        lastAiUpdateNanos = 0L
        lastPoliceImpactNanos = 0L
    }

    // Ray-sample the path so both player shots and police fire stop at solid geometry.
    private fun hasClearLineOfSight(
        fromX: Float,
        fromZ: Float,
        toX: Float,
        toZ: Float,
        ignoredTarget: WorldActor? = null,
        ignoredVehicle: WorldActor? = null
    ): Boolean {
        val dx = toX - fromX
        val dz = toZ - fromZ
        val range = sqrt(dx * dx + dz * dz)
        if (range <= 0.35f) return true
        val steps = (range / 0.25f).toInt().coerceIn(2, 32)
        for (stepIndex in 1 until steps) {
            val fraction = stepIndex.toFloat() / steps
            val sampleX = fromX + dx * fraction
            val sampleZ = fromZ + dz * fraction
            val blocked = actors.any { obstacle ->
                obstacle !== ignoredTarget && obstacle !== ignoredVehicle &&
                    when (obstacle.kind) {
                        1, 4, 6, 7, 8, 11, 12, 17, 19, 21, 22, 23, 24, 34 ->
                            actorBlocksPosition(sampleX, sampleZ, obstacle, false)
                        else -> false
                    }
            }
            if (blocked) return false
        }
        return true
    }

    private fun hasClearShot(target: WorldActor): Boolean =
        hasClearLineOfSight(playerX, playerZ, target.x, target.z, ignoredTarget = target, ignoredVehicle = drivingVehicle)

    @Synchronized
    fun fireWeapon(): String {
        if (!playing) return "PRESS PLAY FIRST"
        // Drive-by shooting is not implemented yet; prevent invisible shots and ammo loss in a car.
        if (driving) return "EXIT VEHICLE TO FIRE"
        val fireNow = System.nanoTime()
        if (magazineAmmo <= 0) return "MAGAZINE EMPTY / PRESS RELOAD"
        if (lastWeaponFireNanos != 0L && fireNow - lastWeaponFireNanos < 380_000_000L) return "WEAPON COOLING DOWN"
        // Prefer targets in the direction the player last moved. This gives the
        // mobile controls a simple, predictable aiming cone instead of auto-hitting
        // an enemy directly behind the player.
        val aimLength = sqrt(lastPlayerDirectionX * lastPlayerDirectionX +
            lastPlayerDirectionZ * lastPlayerDirectionZ)
        val hasAimDirection = aimLength > 0.15f
        // Scan the enemy list once instead of building filtered/mapped lists and
        // a Triple for every candidate on each weapon press.
        var target: WorldActor? = null
        var nearestTargetRange = Float.MAX_VALUE
        var hasNearbyEnemy = false
        var hasFacingEnemy = false
        for (actor in actors) {
            if (actor.kind != 3) continue
            val dx = actor.x - playerX
            val dz = actor.z - playerZ
            val rangeSquared = dx * dx + dz * dz
            if (rangeSquared >= 5.2f * 5.2f) continue
            hasNearbyEnemy = true
            val range = sqrt(rangeSquared)
            val facing = !hasAimDirection || (range > 0.001f &&
                (dx * lastPlayerDirectionX + dz * lastPlayerDirectionZ) /
                (range * aimLength) >= 0.25f)
            if (facing) hasFacingEnemy = true
            if (range < nearestTargetRange && facing && hasClearShot(actor)) {
                nearestTargetRange = range
                target = actor
            }
        }
        if (target == null) {
            return when {
                hasFacingEnemy -> "ЦЕЛЬ ЗА ПРЕГРАДОЙ"
                hasNearbyEnemy -> "ПОВЕРНИСЬ К ПРОТИВНИКУ"
                !prologueComplete && (prologueStage == 8 || prologueStage == 14) -> "NO POLICE IN RANGE"
                else -> "NO TARGET IN RANGE"
            }
        }
        magazineAmmo--
        lastWeaponFireNanos = fireNow
        lastShotStartX = playerX
        lastShotStartZ = playerZ
        lastShotX = target.x
        lastShotZ = target.z
        lastShotNanos = fireNow
        actors.remove(target)
        if (!prologueComplete && prologueStage == 4) {
            return "ОХРАННИК УСТРАНЁН / ОСВОБОДИ МАЙКЛА"
        }
        if (!prologueComplete && prologueStage == 8) {
            return if (actors.none { it.kind == 3 }) "ПУТЬ СВОБОДЕН / ИДИ К БРЭДУ" else "ПОЛИЦЕЙСКИЙ УСТРАНЁН"
        }
        if (!prologueComplete && prologueStage == 14) {
            return if (actors.none { it.kind == 3 }) "ДВОР ОЧИЩЕН / НАЙДИ ВЫХОД К МАШИНЕ" else "ПОЛИЦЕЙСКИЙ УСТРАНЁН"
        }
        wantedLevel = (wantedLevel + 1).coerceAtMost(5)
        return "TARGET CLEARED  /  HEAT " + wantedLevel + "  /  AMMO " + magazineAmmo + "/12"
    }

    @Synchronized
    fun reloadWeapon(): String {
        if (!playing) return "PRESS PLAY FIRST"
        if (magazineAmmo >= 12) return "MAGAZINE ALREADY FULL"
        if (reserveAmmo <= 0) return "NO RESERVE AMMO"
        val loaded = minOf(12 - magazineAmmo, reserveAmmo)
        magazineAmmo += loaded
        reserveAmmo -= loaded
        return "RELOADED  /  $magazineAmmo IN MAGAZINE  /  $reserveAmmo RESERVE"
    }

    @Synchronized
    private fun updateWorldAi() {
        if (!playing) {
            lastAiUpdateNanos = 0L
            return
        }
        val now = System.nanoTime()
        if (lastAiUpdateNanos == 0L) lastAiUpdateNanos = now
        val dt = ((now - lastAiUpdateNanos) / 1_000_000_000.0).toFloat().coerceIn(0f, 0.05f)
        lastAiUpdateNanos = now

        // Dave Norton enters the snowfield, raises his weapon, then the ambush resolves.
        if (cityWorld && !prologueComplete && prologueStage == 9) {
            var dave = actors.firstOrNull { it.kind == 27 && it.style == 5 }
            if (ambushStartNanos == 0L) ambushStartNanos = now
            // Recover a missing Dave actor from an interrupted or partially corrupted save.
            // Without this guard the ambush could remain permanently stuck on "watch the scene".
            if (dave == null && !ambushResolved && now - ambushStartNanos > 1_000_000_000L) {
                dave = WorldActor(27, 3.35f, -12.4f, style = 5)
                actors.add(dave!!)
            }
            // The Brad body is the interaction target for leaving this scene; restore it if
            // an older save retained the resolved flag but lost the actor record.
            if (ambushResolved && actors.none { it.kind == 29 && it.style == 9 }) {
                actors.add(WorldActor(29, 3.35f, -12.4f, style = 9))
            }
            if (dave != null && !ambushResolved) {
                val dx = 1.35f - dave.x
                val dz = -13.1f - dave.z
                val d = sqrt(dx * dx + dz * dz)
                if (d > 0.22f) {
                    val step = minOf(d, dt * 1.25f)
                    dave.x += dx / d * step
                    dave.z += dz / d * step
                    actors.firstOrNull { it.kind == 30 }?.let { gun ->
                        gun.x = dave.x
                        gun.z = dave.z
                    }
                } else if (now - ambushStartNanos > 2_400_000_000L) {
                    val brad = actors.firstOrNull { it.kind == 27 && it.style == 9 }
                    val michael = actors.firstOrNull { it.kind == 27 && it.style == 6 }
                    val bx = brad?.x ?: 3.35f
                    val bz = brad?.z ?: -12.4f
                    val mx = michael?.x ?: -1.45f
                    val mz = michael?.z ?: -11.2f
                    actors.removeAll { it.kind == 27 && (it.style == 9 || it.style == 6) }
                    actors.add(WorldActor(29, bx, bz, style = 9))
                    actors.add(WorldActor(29, mx, mz, style = 6))
                    val paintMark = mergeCityMeshes(
                        bankSphere(0f, -0.34f, 0.36f, 0.14f, 0.10f, 0.055f),
                        bankSphere(-0.09f, -0.31f, 0.34f, 0.075f, 0.055f, 0.045f),
                        bankSphere(0.10f, -0.38f, 0.34f, 0.07f, 0.06f, 0.045f)
                    )
                    actors.add(WorldActor(28, mx, mz, paintMark))
                    ambushResolved = true
                }
            }
        }

        // Brad autonomously plants the second charge on the outer gate.
        if (cityWorld && !prologueComplete && prologueStage == 13) {
            val brad = actors.firstOrNull { it.kind == 27 && it.style == 9 }
            if (brad != null) {
                val dx = -brad.x
                val dz = 5.0f - brad.z
                val d = sqrt(dx * dx + dz * dz)
                if (d > 0.32f) {
                    val step = minOf(d, dt * 1.0f)
                    brad.x += dx / d * step
                    brad.z += dz / d * step
                } else if (actors.none { it.kind == 31 && it.z > 4.0f }) {
                    val charge = mergeCityMeshes(bankBox(0f, -0.36f, 0f, 0.18f, 0.10f, 0.12f))
                    actors.add(WorldActor(31, 0f, 5.0f, charge))
                }
            }
        }

        // Trevor autonomously walks to the vault while the player remains Michael.
        if (cityWorld && !prologueComplete && prologueStage == 1 && (!chargePlaced || trevorReturning)) {
            val trevor = actors.firstOrNull { it.kind == 27 && it.style == 7 }
            if (trevor != null) {
                val targetX = if (chargePlaced) -1.55f else 0f
                val targetZ = if (chargePlaced) 0.75f else -5.15f
                val dx = targetX - trevor.x
                val dz = targetZ - trevor.z
                val d = sqrt(dx * dx + dz * dz)
                if (d > 0.30f) {
                    val step = minOf(d, dt * 1.15f)
                    trevor.x += dx / d * step
                    trevor.z += dz / d * step
                } else if (!chargePlaced) {
                    chargePlaced = true
                    trevorReturning = true
                    val charge = mergeCityMeshes(bankBox(0f, -0.42f, 0f, 0.18f, 0.10f, 0.12f), bankBox(0f, -0.30f, 0f, 0.08f, 0.06f, 0.08f))
                    actors.add(WorldActor(31, 0f, -5.15f, charge))
                } else {
                    trevorReturning = false
                }
            }
        }

        // A freight train crosses the North Yankton rail line during the getaway.
        // Trevor's escape car can collide with it, triggering the crash and police ambush.
        if (cityWorld && !prologueComplete && prologueStage == 7) {
            var train = actors.firstOrNull { it.kind == 33 }
            if (train == null) {
                val trainMesh = mergeCityMeshes(
                    bankBox(0f, -0.02f, 0f, 1.65f, 0.38f, 0.62f),
                    bankBox(-0.48f, 0.39f, 0f, 0.62f, 0.42f, 0.54f),
                    bankBox(0.78f, 0.10f, 0f, 0.42f, 0.22f, 0.58f),
                    bankBox(-0.48f, 0.69f, 0f, 0.28f, 0.06f, 0.30f),
                    bankBox(-0.98f, -0.28f, -0.34f, 0.22f, 0.22f, 0.16f),
                    bankBox(-0.98f, -0.28f, 0.34f, 0.22f, 0.22f, 0.16f),
                    bankBox(0.78f, -0.28f, -0.34f, 0.22f, 0.22f, 0.16f),
                    bankBox(0.78f, -0.28f, 0.34f, 0.22f, 0.22f, 0.16f)
                )
                train = WorldActor(33, -10.0f, -12.0f, trainMesh)
                actors.add(train)
            } else {
                train.x += dt * 3.2f
                if (train.x > 10.0f) train.x = -10.0f
            }
            if (driving && distance(playerX, playerZ, train.x, train.z) < 1.85f) {
                // Crash checkpoint: the train hits the getaway car and Trevor takes over.
                driving = false
                drivingVehicle = null
                prologueStage = 8
                selectedHero = 2
                wantedLevel = 0
                health = 100
                lastProloguePoliceShotNanos = 0L
                // Spawn Trevor just outside the wreck so the new collision bounds cannot trap him.
                playerX = -1.35f
                playerZ = -10.3f
                actors.removeAll {
                    it.kind == 22 || it.kind == 3 ||
                        (it.kind == 27 && (it.style == 6 || it.style == 7))
                }
                actors.removeAll { it.kind == 33 || it.kind == 34 || it.kind == 35 }
                // Visible wreckage remains at the crash site while Trevor fights the police.
                val wreck = mergeCityMeshes(
                    bankBox(0f, -0.02f, 0f, 0.95f, 0.28f, 0.48f),
                    bankBox(-0.55f, 0.16f, 0f, 0.38f, 0.20f, 0.43f),
                    bankBox(0.52f, 0.08f, 0f, 0.40f, 0.14f, 0.46f),
                    bankBox(-0.92f, -0.22f, -0.30f, 0.22f, 0.18f, 0.15f),
                    bankBox(-0.92f, -0.22f, 0.30f, 0.22f, 0.18f, 0.15f),
                    bankBox(0.72f, -0.22f, -0.30f, 0.22f, 0.18f, 0.15f),
                    bankBox(0.72f, -0.22f, 0.30f, 0.22f, 0.18f, 0.15f)
                )
                actors.add(WorldActor(34, 0f, -10.35f, wreck, paint = 4))
                val smoke = mergeCityMeshes(
                    bankSphere(-0.25f, 0.42f, 0f, 0.20f, 0.25f, 0.20f),
                    bankSphere(0.04f, 0.70f, 0.02f, 0.25f, 0.29f, 0.24f),
                    bankSphere(0.30f, 0.96f, 0.03f, 0.18f, 0.22f, 0.18f)
                )
                actors.add(WorldActor(35, 0f, -10.35f, smoke))
                actors.add(WorldActor(27, -1.45f, -11.2f, style = 6))
                val bradAtRendezvous = actors.firstOrNull { it.kind == 27 && it.style == 9 }
                if (bradAtRendezvous != null) {
                    bradAtRendezvous.x = 3.35f
                    bradAtRendezvous.z = -13.2f
                } else {
                    actors.add(WorldActor(27, 3.35f, -13.2f, style = 9))
                }
                actors.add(WorldActor(3, -1.8f, -8.0f, style = 4))
                actors.add(WorldActor(3, 1.8f, -8.1f, style = 5))
            }
        }

        // Four traffic streams follow the two road axes and share the same signal phase
        // as the rendered heads. Explicit route styles keep movement independent of list order.
        // Capture every vehicle's position before moving any car, without allocating per frame.
        val trafficCount = captureActorFrame(24)
        val verticalGreen = (now / 14_000_000_000L) % 2L == 0L
        for (frameIndex in 0 until trafficCount) {
            val car = actorFrameActors[frameIndex] ?: continue
            val startX = actorFrameX[frameIndex]
            val startZ = actorFrameZ[frameIndex]
            val route = car.style.coerceIn(0, 3)
            val axis = route / 2 // 0 = north/south, 1 = east/west
            val direction = if (route % 2 == 0) 1f else -1f
            val coordinate = if (axis == 0) startZ else startX
            val lane = if (axis == 0) startX else startZ
            val targetLane = when (route) {
                0 -> -1.05f
                1 -> 1.05f
                2 -> 1.05f
                else -> -1.05f
            }
            val easedLane = lane + (targetLane - lane) * (dt * 2.5f).coerceIn(0f, 1f)

            var vehicleAhead = false
            var gapAhead = Float.POSITIVE_INFINITY
            var leadCoordinate = 0f
            for (otherIndex in 0 until trafficCount) {
                val other = actorFrameActors[otherIndex] ?: continue
                if (other === car || other.style.coerceIn(0, 3) / 2 != axis) continue
                val otherX = actorFrameX[otherIndex]
                val otherZ = actorFrameZ[otherIndex]
                val otherLane = if (axis == 0) otherX else otherZ
                if (kotlin.math.abs(otherLane - easedLane) >= 0.72f) continue
                val otherCoordinate = if (axis == 0) otherZ else otherX
                val signedGap = (otherCoordinate - coordinate) * direction
                if (signedGap <= 0f) continue
                val gap = kotlin.math.abs(otherCoordinate - coordinate)
                if (gap < gapAhead) {
                    vehicleAhead = true
                    gapAhead = gap
                    leadCoordinate = otherCoordinate
                }
            }
            val cruiseSpeed = if (route % 2 == 0) 1.45f else 1.25f
            val axisGreen = if (axis == 0) verticalGreen else !verticalGreen
            val insideRedApproach = if (direction > 0f) {
                coordinate in -3.72f..-2.30f
            } else {
                coordinate in 2.30f..3.72f
            }
            val stoppedBySignal = !axisGreen && insideRedApproach
            // Keep a full vehicle-length gap, including behind a car waiting at red.
            val followingTooClose = vehicleAhead && gapAhead < 1.65f
            val speed = when {
                stoppedBySignal || followingTooClose -> 0f
                vehicleAhead && gapAhead < 3.2f -> cruiseSpeed * 0.28f
                else -> cruiseSpeed
            }
            var nextCoordinate = if (stoppedBySignal) {
                if (direction > 0f) -3.55f else 3.55f
            } else {
                coordinate + direction * dt * speed
            }
            if (!stoppedBySignal && followingTooClose) {
                nextCoordinate = leadCoordinate - direction * 1.65f
            }
            if (nextCoordinate > 15.0f) nextCoordinate = -15.0f
            if (nextCoordinate < -15.0f) nextCoordinate = 15.0f
            if (axis == 0) {
                car.x = easedLane
                car.z = nextCoordinate
            } else {
                car.z = easedLane
                car.x = nextCoordinate
            }
        }

        // Pedestrians use the same immutable-snapshot rule to keep spacing stable.
        val pedestrianCount = captureActorFrame(23)
        for (frameIndex in 0 until pedestrianCount) {
            val npc = actorFrameActors[frameIndex] ?: continue
            val startX = actorFrameX[frameIndex]
            val startZ = actorFrameZ[frameIndex]
            val baseSpeed = if (npc.style % 2 == 0) 0.34f else -0.29f
            val verticalSidewalk = kotlin.math.abs(startX) >= kotlin.math.abs(startZ)
            val sidewalkLane = if (verticalSidewalk) {
                if (startX < 0f) -2.75f else 2.75f
            } else {
                if (startZ < 0f) -2.75f else 2.75f
            }
            if (verticalSidewalk) npc.x = sidewalkLane else npc.z = sidewalkLane
            var walkerAhead = false
            for (otherIndex in 0 until pedestrianCount) {
                val other = actorFrameActors[otherIndex] ?: continue
                if (other === npc) continue
                val otherX = actorFrameX[otherIndex]
                val otherZ = actorFrameZ[otherIndex]
                val isAhead = if (verticalSidewalk) {
                    kotlin.math.abs(otherX - sidewalkLane) < 0.42f &&
                        (otherZ - startZ) * baseSpeed > 0f &&
                        kotlin.math.abs(otherZ - startZ) < 0.95f
                } else {
                    kotlin.math.abs(otherZ - sidewalkLane) < 0.42f &&
                        (otherX - startX) * baseSpeed > 0f &&
                        kotlin.math.abs(otherX - startX) < 0.95f
                }
                if (isAhead) {
                    walkerAhead = true
                    break
                }
            }
            val speed = if (walkerAhead) baseSpeed * 0.18f else baseSpeed
            if (verticalSidewalk) {
                npc.z = startZ + speed * dt
                if (npc.z > 14.2f) npc.z = -14.2f
                if (npc.z < -14.2f) npc.z = 14.2f
            } else {
                npc.x = startX + speed * dt
                if (npc.x > 14.2f) npc.x = -14.2f
                if (npc.x < -14.2f) npc.x = 14.2f
            }
        }

        // Bank guard rushes Michael, grabs him and tears off his mask.
        // The player remains in control of Trevor while this short beat plays.
        if (!prologueComplete && prologueStage == 4) {
            val guard = actors.firstOrNull { it.kind == 3 }
            val michael = actors.firstOrNull { it.kind == 27 && it.style == 6 }
            if (guard != null && michael != null) {
                val dx = michael.x - guard.x
                val dz = michael.z - guard.z
                val gap = sqrt(dx * dx + dz * dz).coerceAtLeast(0.001f)
                if (gap > 0.72f) {
                    val step = minOf(gap - 0.72f, dt * 1.45f)
                    guard.x += dx / gap * step
                    guard.z += dz / gap * step
                } else {
                    michael.x = guard.x - 0.34f
                    michael.z = guard.z + 0.12f
                    if (actors.none { it.kind == 32 }) {
                        val tornMask = mergeCityMeshes(
                            bankBox(-0.04f, -0.35f, 0f, 0.16f, 0.035f, 0.07f),
                            bankBox(0.04f, -0.34f, 0.025f, 0.055f, 0.025f, 0.07f)
                        )
                        actors.add(WorldActor(32, michael.x + 0.34f, michael.z + 0.18f, tornMask))
                    }
                }
            }
        }

        // North Yankton firefights: officers reposition and return fire in both
        // the roadside shootout and the later bank-yard escape.
        if (!prologueComplete && (prologueStage == 8 || prologueStage == 14)) {
            var officerCount = 0
            for (officer in actors) {
                if (officer.kind != 3) continue
                val index = officerCount++
                val dx = playerX - officer.x
                val dz = playerZ - officer.z
                val distanceToPlayer = sqrt(dx * dx + dz * dz).coerceAtLeast(0.001f)
                // Officers approach from alternating sides instead of stacking
                // directly on top of one another in the player's position.
                val flank = if (index % 2 == 0) -1f else 1f
                val targetX = playerX + (-dz / distanceToPlayer) * flank * 1.35f
                val targetZ = playerZ + (dx / distanceToPlayer) * flank * 1.35f
                val flankDx = targetX - officer.x
                val flankDz = targetZ - officer.z
                val flankDistance = sqrt(flankDx * flankDx + flankDz * flankDz).coerceAtLeast(0.001f)
                if (distanceToPlayer > 2.8f) {
                    val advance = (dt * 0.42f).coerceAtMost(flankDistance)
                    officer.x += flankDx / flankDistance * advance
                    officer.z += flankDz / flankDistance * advance
                } else {
                    officer.x += (-dz / distanceToPlayer) * flank * dt * 0.22f
                    officer.z += (dx / distanceToPlayer) * flank * dt * 0.22f
                }
                officer.x = officer.x.coerceIn(-14.5f, 14.5f)
                officer.z = officer.z.coerceIn(-14.5f, 14.5f)
            }

            // Officers can only hit the player when no solid wall, car, or wreck blocks the line.
            // Keep this hot gameplay loop allocation-free: it runs on every frame.
            var closestVisibleOfficer = Float.POSITIVE_INFINITY
            for (officer in actors) {
                if (officer.kind != 3) continue
                val range = distance(playerX, playerZ, officer.x, officer.z)
                if (range < 7.0f && range < closestVisibleOfficer &&
                    hasClearLineOfSight(officer.x, officer.z, playerX, playerZ, ignoredTarget = officer)
                ) {
                    closestVisibleOfficer = range
                }
            }
            if (closestVisibleOfficer.isFinite() &&
                now - lastProloguePoliceShotNanos >= 1_250_000_000L) {
                lastProloguePoliceShotNanos = now
                val damage = if (covering) 2 else if (closestVisibleOfficer < 3.6f) 10 else 7
                health = (health - damage).coerceAtLeast(0)
                if (health == 0) {
                    // Stage-specific checkpoints keep both firefights playable on mobile.
                    health = 65
                    if (prologueStage == 14) {
                        playerX = 0f
                        playerZ = 4.2f
                        var index = 0
                        for (officer in actors) {
                            if (officer.kind != 3) continue
                            officer.x = when (index) { 0 -> -2.0f; 1 -> 0f; else -> 2.0f }
                            officer.z = if (index == 1) 7.8f else 7.1f
                            index++
                        }
                    } else {
                        playerX = 0f
                        playerZ = -10.3f
                        var index = 0
                        for (officer in actors) {
                            if (officer.kind != 3) continue
                            officer.x = if (index % 2 == 0) -1.8f else 1.8f
                            officer.z = -8.0f
                            index++
                        }
                    }
                }
            } else if (officerCount == 0) {
                lastProloguePoliceShotNanos = 0L
            }
            return
        }

        if (wantedLevel <= 0) {
            wantedEscapeStartNanos = 0L
            return
        }
        val desiredPolice = (1 + wantedLevel / 2).coerceAtMost(3)
        val currentPolice = actors.count { it.kind == 22 }
        if (currentPolice < desiredPolice) {
            val spawn = when (currentPolice) {
                0 -> Pair(-14f, -14f)
                1 -> Pair(14f, -14f)
                else -> Pair(-14f, 14f)
            }
            addPoliceCar(spawn.first, spawn.second)
        }
        var patrolIndex = 0
        for (police in actors) {
            if (police.kind != 22) continue
            val index = patrolIndex++
            // Patrol cars aim slightly ahead of a moving player instead of following
            // the exact current position. Different offsets make pursuit less robotic.
            val leadSeconds = 0.55f + wantedLevel * 0.10f
            val laneOffset = if (index % 2 == 0) 0.48f else -0.48f
            val targetX = playerX + lastPlayerDirectionX * leadSeconds + lastPlayerDirectionZ * laneOffset
            val targetZ = playerZ + lastPlayerDirectionZ * leadSeconds - lastPlayerDirectionX * laneOffset
            val dx = targetX - police.x
            val dz = targetZ - police.z
            val distanceToPlayer = sqrt(dx * dx + dz * dz).coerceAtLeast(0.001f)
            if (distanceToPlayer > 1.0f) {
                val speed = 0.9f + wantedLevel * 0.25f
                police.x += dx / distanceToPlayer * speed * dt
                police.z += dz / distanceToPlayer * speed * dt
            } else if (now - lastPoliceImpactNanos > 1_200_000_000L) {
                lastPoliceImpactNanos = now
                health = (health - if (covering) 2 else (5 + wantedLevel)).coerceAtLeast(0)
                if (health == 0) {
                    health = 100
                    playerX = 0f
                    playerZ = 5.2f
                    driving = false
                    drivingVehicle = null
                    wantedLevel = (wantedLevel - 1).coerceAtLeast(0)
                }
            }
        }

        // Lose the wanted level by staying out of police sight for seven seconds.
        var closestPolice = Float.MAX_VALUE
        for (police in actors) {
            if (police.kind != 22) continue
            val range = distance(playerX, playerZ, police.x, police.z)
            if (range < closestPolice) closestPolice = range
        }
        if (closestPolice > 9.0f) {
            if (wantedEscapeStartNanos == 0L) wantedEscapeStartNanos = now
            if (now - wantedEscapeStartNanos >= 7_000_000_000L) {
                wantedLevel = (wantedLevel - 1).coerceAtLeast(0)
                wantedEscapeStartNanos = 0L
                if (wantedLevel == 0 && !prologueComplete && prologueStage == 6) {
                    prologueStage = 7
                    cash += 500
                } else if (wantedLevel == 0 && prologueComplete && missionStage == 2) {
                    missionStage = 3
                    cash += 1500
                    // Brad died in North Yankton; never recreate him in Los Santos.
                    actors.removeAll { it.kind == 27 && it.style == 9 }
                }
                val keepPolice = if (wantedLevel == 0) 0 else (1 + wantedLevel / 2).coerceAtMost(3)
                // Keep the closest patrol cars without allocating a sorted copy.
                var policeCount = 0
                for (actor in actors) if (actor.kind == 22) policeCount++
                while (policeCount > keepPolice) {
                    var farthestPolice: WorldActor? = null
                    var farthestDistance = -1f
                    for (actor in actors) {
                        if (actor.kind != 22) continue
                        val range = distance(playerX, playerZ, actor.x, actor.z)
                        if (range > farthestDistance) {
                            farthestDistance = range
                            farthestPolice = actor
                        }
                    }
                    val removePolice = farthestPolice ?: break
                    actors.remove(removePolice)
                    policeCount--
                }
            }
        } else {
            wantedEscapeStartNanos = 0L
        }
    }

    @Synchronized
    fun vehicleActionText(): String {
        if (!playing) return "START PLAY FIRST"
        if (driving) {
            val vehicle = drivingVehicle ?: return "VEHICLE STATE INVALID / CANNOT EXIT"
            val worldLimit = when {
                cityWorld && !prologueComplete -> 18.0f
                cityWorld -> 31.5f
                else -> 15.2f
            }
            // Probe four deterministic exit points without allocating a List, Pair objects,
            // or predicate closures every time the player presses the vehicle action.
            var exitX = 0f
            var exitZ = 0f
            var exitFound = false
            fun considerExit(candidateX: Float, candidateZ: Float) {
                if (exitFound ||
                    distance(candidateX, candidateZ, vehicle.x, vehicle.z) < 1.0f
                ) return
                for (actor in actors) {
                    if (actorBlocksPosition(candidateX, candidateZ, actor, vehicleMode = false)) return
                }
                exitX = candidateX
                exitZ = candidateZ
                exitFound = true
            }
            considerExit((playerX + 1.25f).coerceIn(-worldLimit, worldLimit), playerZ)
            considerExit((playerX - 1.25f).coerceIn(-worldLimit, worldLimit), playerZ)
            considerExit(playerX, (playerZ + 1.25f).coerceIn(-worldLimit, worldLimit))
            considerExit(playerX, (playerZ - 1.25f).coerceIn(-worldLimit, worldLimit))
            if (!exitFound) return "NO ROOM TO EXIT"
            playerX = exitX
            playerZ = exitZ
            driving = false
            drivingVehicle = null
            return "EXITED VEHICLE"
        }
        val requiredVehicleStyle = when {
            cityWorld && prologueComplete && missionStage == 4 -> 11
            cityWorld && prologueComplete && missionStage == 8 -> 12
            else -> -1
        }
        // Scan once without filter/map/pair allocations; retain the closest reachable car.
        var nearest: WorldActor? = null
        var nearestDistance = 2.0f
        for (actor in actors) {
            if (actor.kind != 19 ||
                (requiredVehicleStyle >= 0 && actor.style != requiredVehicleStyle) ||
                (!prologueComplete && prologueStage == 5 &&
                    distance(actor.x, actor.z, 0f, 7.2f) >= 1.0f)
            ) continue
            val range = distance(playerX, playerZ, actor.x, actor.z)
            if (range < nearestDistance && hasClearShot(actor)) {
                nearest = actor
                nearestDistance = range
            }
        }
        if (nearest == null) {
            return when (requiredVehicleStyle) {
                11 -> "НАЙДИ МОТОЦИКЛ ДЛЯ ВОЗВРАТА"
                10 -> "НАЙДИ ФУРГОН ДЛЯ ДОСТАВКИ"
                12 -> "НАЙДИ ВНЕДОРОЖНИК ДЛЯ СИМЕОНА"
                else -> "NO CAR NEARBY / CHECK CLEAR ACCESS"
            }
        }
        playerX = nearest.x
        playerZ = nearest.z
        drivingVehicle = nearest
        driving = true
        // Vehicle state must not inherit pedestrian cover or sprint modifiers.
        covering = false
        sprinting = false
        if (cityWorld && !prologueComplete && prologueStage == 5) {
            prologueStage = 6
            wantedLevel = wantedLevel.coerceAtLeast(2)
            wantedEscapeStartNanos = 0L
            return "GETAWAY STARTED / POLICE PURSUIT"
        }
        if (cityWorld && prologueComplete && missionStage == 1) {
            missionStage = 2
            wantedLevel = wantedLevel.coerceAtLeast(1)
            wantedEscapeStartNanos = 0L
            return "GETAWAY STARTED / HEAT " + wantedLevel
        }
        if (cityWorld && prologueComplete && missionStage == 4 && nearest.style == 11) {
            missionStage = 5
            return "МОТОЦИКЛ НАЙДЕН. ВОЗВРАЩАЙСЯ К ЛАМАРУ."
        }
        if (cityWorld && prologueComplete && missionStage == 8 && nearest.style == 12) {
            missionStage = 9
            return "ВНЕДОРОЖНИК НАЙДЕН. ВЕРНИСЬ К СИМЕОНУ."
        }
        return "ENTERED VEHICLE"
    }

    @Synchronized
    fun toggleVehicle(): Boolean {
        val wasDriving = driving
        vehicleActionText()
        // Mission-specific entry messages differ from the generic message, but
        // entering or leaving a vehicle must still report a successful toggle.
        return wasDriving != driving
    }

    fun toggleGrid() {
        showGrid = !showGrid
    }

    @Synchronized
    fun toggleSprint(): String {
        if (!playing) return "START PLAY FIRST"
        if (driving) {
            sprinting = false
            return "SPRINT IS UNAVAILABLE WHILE DRIVING"
        }
        covering = false
        sprinting = !sprinting
        return if (sprinting) "SPRINT ON" else "SPRINT OFF"
    }

    @Synchronized
    fun toggleCover(): String {
        if (!playing || driving) return "COVER IS UNAVAILABLE"
        if (covering) { covering = false; return "LEFT COVER" }
        val nearbyCover = actors.any { actor ->
            val supportedCover = actor.kind in setOf(1, 4, 6, 7, 8, 12, 17, 19, 22, 34)
            if (!supportedCover) {
                false
            } else {
                // Bank meshes may be stored as world-offset boxes around actor origin;
                // measure to the nearest point on the actual box, not its origin.
                val distanceToCover = if (actor.kind in setOf(4, 6, 7, 8, 12, 17)) {
                    val bounds = actor.collisionBounds
                    if (bounds != null) {
                        val nearestX = playerX.coerceIn(actor.x + bounds[0], actor.x + bounds[1])
                        val nearestZ = playerZ.coerceIn(actor.z + bounds[2], actor.z + bounds[3])
                        distance(playerX, playerZ, nearestX, nearestZ)
                    } else distance(playerX, playerZ, actor.x, actor.z)
                } else {
                    distance(playerX, playerZ, actor.x, actor.z)
                }
                distanceToCover in 0.55f..2.35f
            }
        }
        if (!nearbyCover) return "MOVE CLOSE TO A WALL OR CAR"
        covering = true
        sprinting = false
        return "IN COVER — POLICE DAMAGE REDUCED"
    }

    @Synchronized
    fun useMedkit(): String {
        if (!playing) return "START PLAY FIRST"
        if (medkitInventory <= 0) return "NO MEDKITS - FIND GREEN KITS"
        if (health >= 100) return "HEALTH ALREADY FULL"
        medkitInventory--
        health = (health + 40).coerceAtMost(100)
        return "MEDKIT USED / HP $health"
    }

    @Synchronized
    fun buyMedkit(): String {
        if (!playing) return "START PLAY FIRST"
        if (medkitInventory >= 9) return "MEDKIT BAG IS FULL"
        if (cash < 250) return "NOT ENOUGH CASH / NEED 250"
        cash -= 250
        medkitInventory++
        return "MEDKIT BOUGHT / CASH $" + cash
    }

    @Synchronized
    fun garageAction(): String {
        if (!playing || !cityWorld) return "GARAGE IS ONLY IN CITY MODE"
        val car = drivingVehicle
        if (!driving || car == null) return "ENTER A CAR FIRST"
        val station = actors.filter { it.kind == 26 && it.style == 1 }
            .minByOrNull { distance(playerX, playerZ, it.x, it.z) }
        if (station == null || distance(playerX, playerZ, station.x, station.z) > 3.4f) {
            return "DRIVE TO THE GARAGE BAY"
        }
        if (missionStage == 7) {
            return "СЛОЖНОСТИ: следующая сюжетная миссия ещё разрабатывается."
        }
        if (cash < 400) return "PAINT COSTS 400"
        cash -= 400
        car.paint = (car.paint + 1) % 5
        val paintName = listOf("RED", "BLUE", "GOLD", "BLACK", "GREEN")[car.paint]
        return "CAR RESPRAYED " + paintName + " / CASH $" + cash
    }

    fun toggleLighting(): String {
        bright = !bright
        return if (bright) "DAY LIGHTING" else "NIGHT LIGHTING"
    }

    @Synchronized
    fun togglePlay() {
        playing = !playing
        if (!playing) {
            driving = false
            drivingVehicle = null
            covering = false
        }
    }

    @Synchronized
    fun storyText(): String {
        if (!cityWorld) return "СЮЖЕТ ГОРОДА\nПереключись в режим City World, чтобы начать кампанию."
        if (!prologueComplete) {
            return when (prologueStage) {
                0 -> "ПРОЛОГ — ОГРАБЛЕНИЕ БАНКА\n\nМайкл управляет заложниками. Брэд помогает ему держать банк под контролем. Тревор готовится установить заряд.\n\nЗАДАНИЕ: подойди к Брэду и нажми TALK."
                1 -> if (!chargePlaced) "ПРОЛОГ — ТРЕВОР СТАВИТ ЗАРЯД\n\nТревор самостоятельно идёт к двери хранилища. Не переключайся на него — продолжай управлять Майклом.\n\nЗАДАНИЕ: дождись установки заряда." else if (trevorReturning) "ПРОЛОГ — ТРЕВОР ВОЗВРАЩАЕТСЯ\n\nЗаряд уже установлен. Тревор возвращается к команде, а Майкл готовится активировать взрыв.\n\nЗАДАНИЕ: дождись, пока Тревор вернётся." else "ПРОЛОГ — ТЕЛЕФОН МАЙКЛА\n\nТревор вернулся после установки заряда. Игрок всё это время управляет Майклом.\n\nЗАДАНИЕ: открой PHONE и выбери CONTACTS → DETONATE → CALL, чтобы взорвать дверь хранилища."
                2 -> "ПРОЛОГ — ТЕЛЕФОН МАЙКЛА\n\nОткрой телефон и выбери Detonate."
                3 -> "ПРОЛОГ — ЗАБРАТЬ ДЕНЬГИ\n\nВзрыв открыл хранилище. Забери три сумки с деньгами, пока полиция не перекрыла выход.\n\nЗАДАНИЕ: собери сумки $score/$coinTarget."
                4 -> "ПРОЛОГ — ОХРАННИК ХВАТАЕТ МАЙКЛА\n\nКогда команда забирает деньги, охранник хватает Майкла и срывает с него маску. Управление переходит к Тревору.\n\nЗАДАНИЕ: устрани охранника кнопкой FIRE и освободи Майкла."
                13 -> "ПРОЛОГ — ВТОРОЙ ЗАРЯД\n\nБрэд самостоятельно устанавливает взрывчатку на наружные ворота.\n\nЗАДАНИЕ: прикрывай Брэда."
                14 -> "ПРОЛОГ — ПЕРЕСТРЕЛКА У БАНКА\n\nВорота взорваны. Полиция атакует двор. Переключайся между Майклом и Тревором.\n\nЗАДАНИЕ: устрани полицейских."
                15 -> "ПРОЛОГ — ПОБЕГ\n\nКоманда пробивается к автомобилю.\n\nЗАДАНИЕ: доберись до машины."
                5 -> "ПРОЛОГ — ВЫХОД ИЗ БАНКА\n\nМайкл свободен. Команда покидает банк, впереди ждёт машина для побега.\n\nЗАДАНИЕ: доберись до машины и нажми DRIVE."
                6 -> "ПРОЛОГ — ПОЛИЦЕЙСКАЯ ПОГОНЯ\n\nМайкл ведёт машину через заснеженный Людендорф. Патрули преследуют команду.\n\nЗАДАНИЕ: оторвись от полиции и сбрось уровень розыска."
                7 -> "ПРОЛОГ — ЖЕЛЕЗНОДОРОЖНЫЙ ПЕРЕЕЗД\n\nВпереди переезд. Машину ждёт столкновение с поездом.\n\nЗАДАНИЕ: доедь до переезда."
                8 -> "ПРОЛОГ — ПЕРЕСТРЕЛКА ЗА ТРЕВОРА\n\nПосле аварии управление у Тревора. Он отбивается от полицейских и пытается добраться до Майкла и Брэда.\n\nЗАДАНИЕ: перестреляй полицейских кнопкой FIRE, затем подойди к Брэду."
                9 -> if (ambushResolved) "ПРОЛОГ — ПОСЛЕДСТВИЯ ЗАСАДЫ ФИБ\n\nБрэд погибает от настоящей пули. Майкл падает после попадания красящего заряда и притворяется мёртвым. Тревор не знает, что Майкл выжил.\n\nЗАДАНИЕ: подойди к Брэду." else "ПРОЛОГ — ЗАСАДА ФИБ\n\nДэйв Нортон выходит из-за кордона и медленно приближается с оружием.\n\nЗАДАНИЕ: наблюдай за сценой."
                10 -> "ПРОЛОГ — ПОБЕГ ТРЕВОРА\n\nТревор хватает заложницу, чтобы прорваться через полицейский кордон.\n\nЗАДАНИЕ: подойди к заложнице."
                11 -> "ПРОЛОГ — ПОБЕГ ЧЕРЕЗ СНЕГ\n\nТревор отпускает заложницу и убегает от полиции через снежное поле.\n\nЗАДАНИЕ: доберись до края местности."
                else -> "ПРОЛОГ — ПОХОРОНЫ МАЙКЛА\n\nМайкл жив и тайно наблюдает за собственными похоронами.\n\nЗАДАНИЕ: найди Майкла у ограды."
            }
        }
        return when (missionStage) {
            0 -> "МИССИЯ 1 — ФРАНКЛИН И ЛАМАР\n\nПрошло несколько лет. Лос-Сантос. Франклин впервые появляется вместе с Ламаром: они отправляются забрать автомобиль.\n\nЗАДАНИЕ: подойди к Ламару и нажми TALK."
            1 -> "МИССИЯ 1 — ЗАБРАТЬ МАШИНУ\n\nЛамар нашёл нужную машину. Франклин должен сесть за руль и вывести её из квартала.\n\nЗАДАНИЕ: сядь в ближайшую машину."
            2 -> "МИССИЯ 1 — УЙТИ ОТ ПОЛИЦИИ\n\nСигнализация подняла шум, и патруль уже рядом. Выведи машину из района.\n\nЗАДАНИЕ: оторвись от полиции."
            3 -> "ПОСЛЕ ПОГОНИ — ВОЗВРАЩЕНИЕ К ЛАМАРУ\n\nИзбавившись от полиции, Франклин должен вернуться к Ламару и обсудить странности с угнанной машиной.\n\nЗАДАНИЕ: найди Ламара и поговори с ним."
            4 -> "МИССИЯ 2 — ВОЗВРАЩЕНИЕ УГНАННОГО\n\nНайди отмеченный мотоцикл и сядь на него. После этого вернись к Ламару.\n\nЗАДАНИЕ: забери нужный мотоцикл."
            5 -> "ВОЗВРАЩЕНИЕ К ЛАМАРУ\n\nМотоцикл найден. Вернись к Ламару и заверши работу.\n\nЗАДАНИЕ: подойди к Ламару и нажми TALK."
            6 -> "МИССИЯ 2 ЗАВЕРШЕНА — ВОЗВРАЩЕНИЕ УГНАННОГО\n\nМотоцикл возвращён, Ламар выплатил вознаграждение. Следующая миссия — «Сложности».\n\nЗАДАНИЕ: поговори с Симеоном у автосалона."
            7 -> "МИССИЯ 3 — СЛОЖНОСТИ\n\nСимеон поручает Франклину забрать внедорожник из дома Майкла. Владелец машины — Джимми.\n\nЗАДАНИЕ: поговори с Симеоном."
            8 -> "МИССИЯ 3 — МАШИНА ДЕ САНТЫ\n\nВнедорожник отмечен на карте. Доберись до дома Майкла и забери автомобиль.\n\nЗАДАНИЕ: сядь в отмеченный внедорожник."
            9 -> "МИССИЯ 3 — ВОЗВРАЩЕНИЕ В АВТОСАЛОН\n\nМашина у тебя. Вернись к Симеону и закончи поручение.\n\nЗАДАНИЕ: вернись к автосалону и поговори с Симеоном."
            10 -> "МИССИЯ 3 ЗАВЕРШЕНА — СЛОЖНОСТИ\n\nВнедорожник доставлен. Симеон недоволен тем, как всё прошло, а Франклин оказался втянут в конфликт с семьёй Де Санта. Следующая глава кампании готовится."
            else -> "СЛЕДУЮЩАЯ ГЛАВА КАМПАНИИ БУДЕТ ДОСТУПНА ПОСЛЕ РАСШИРЕНИЯ СЮЖЕТА."
        }
    }

    @Synchronized
    fun statusText(): String {
        val warning = graphicsError?.let { "GRAPHICS ERROR: $it\n" } ?: ""
        val textureWarning = cityTextureError?.let { "TEXTURE WARNING: $it\n" } ?: ""
        return warning + textureWarning + if (playing) {
            val mission = if (!cityWorld) "COINS $score/$coinTarget" else if (!prologueComplete) when (prologueStage) {
                0 -> "PROLOGUE: CONTROL THE HOSTAGES"
                1 -> if (chargePlaced && !trevorReturning) "PROLOGUE: MICHAEL — PHONE / DETONATE" else if (trevorReturning) "PROLOGUE: TREVOR RETURNS TO CREW" else "PROLOGUE: TREVOR PLANTS THE CHARGE"
                2 -> "PROLOGUE: DETONATE THE VAULT"
                3 -> "PROLOGUE: COLLECT CASH $score/$coinTarget"
                4 -> "PROLOGUE: FREE MICHAEL"
                5 -> "PROLOGUE: GETAWAY CAR"
                6 -> "PROLOGUE: LOSE THE POLICE"
                7 -> "PROLOGUE: REACH THE RAIL CROSSING"
                8 -> if (actors.any { it.kind == 3 }) "PROLOGUE: TREVOR VS POLICE" else "PROLOGUE: APPROACH BRAD"
                13 -> "PROLOGUE: BRAD PLANTS THE EXIT CHARGE"
                14 -> "PROLOGUE: BANK YARD POLICE SHOOTOUT"
                15 -> "PROLOGUE: REACH THE GETAWAY CAR"
                9 -> "PROLOGUE: FIB AMBUSH — BRAD DOWN, MICHAEL FAKES DEATH"
                10 -> "PROLOGUE: TREVOR ESCAPE — REACH THE HOSTAGE"
                11 -> "PROLOGUE: RUN THROUGH THE SNOW"
                else -> "PROLOGUE: MICHAEL'S FUNERAL — FIND MICHAEL"
            } else when (missionStage) {
                0 -> "FRANKLIN & LAMAR: TALK TO LAMAR"
                1 -> "FRANKLIN & LAMAR: GET THE CAR"
                2 -> "FRANKLIN & LAMAR: LOSE THE COPS"
                3 -> "RETURN TO LAMAR AFTER THE CHASE"
                4 -> if (driving && drivingVehicle?.style == 11) "REPOSSESSION: RETURN TO LAMAR" else "REPOSSESSION: FIND THE MARKED MOTORCYCLE"
                5 -> "REPOSSESSION: RETURN TO LAMAR"
                6 -> "REPOSSESSION COMPLETE / COMPLICATIONS NEXT"
                7 -> "COMPLICATIONS: TALK TO SIMEON"
                8 -> "COMPLICATIONS: FIND THE DE SANTA SUV"
                9 -> "COMPLICATIONS: RETURN SUV TO SIMEON"
                10 -> "COMPLICATIONS COMPLETE"
                else -> "NEXT STORY CHAPTER PENDING"
            }
            heroName() + "  /  " + (if (driving) "DRIVING" else if (covering) "IN COVER" else if (sprinting) "SPRINTING" else "ON FOOT") +
                "\nHP " + health +
                "  /  HEAT " + (if (wantedLevel == 0) "CLEAR" else "★".repeat(wantedLevel)) +
                "  /  MED " + medkitInventory +
                "\nAMMO " + magazineAmmo + "/12+" + reserveAmmo +
                "  /  CASH $" + cash +
                "\n" + mission
        } else {
            "CITY EDITOR  /  " + actors.size + " OBJECTS  /  CITY WORLD BUILDER"
        }
    }

    @Synchronized
    fun movePlayer(dx: Float, dz: Float): Boolean {
        if (!playing) return false
        val wasCovering = covering
        if (kotlin.math.abs(dx) + kotlin.math.abs(dz) > 0.001f) covering = false
        val speed = if (driving) 2.0f else if (sprinting) 1.55f else 1.0f
        // Normalize diagonal input, then rotate it into camera-relative world space.
        // UP always moves away from the camera and LEFT/RIGHT stay screen-relative
        // after the player rotates the view around the character.
        val inputLength = sqrt(dx * dx + dz * dz)
        if (inputLength < 0.001f) return false
        val inputMagnitude = minOf(inputLength, 1f)
        val inputRight = dx / inputLength * inputMagnitude
        val inputForward = -dz / inputLength * inputMagnitude
        val movementYaw = Math.toRadians(angleY.toDouble())
        val movementCos = cos(movementYaw).toFloat()
        val movementSin = sin(movementYaw).toFloat()
        val directionX = inputRight * movementCos - inputForward * movementSin
        val directionZ = -inputRight * movementSin - inputForward * movementCos
        val moveX = directionX * speed
        val moveZ = directionZ * speed
        val worldLimit = when {
                cityWorld && !prologueComplete -> 18.0f
                cityWorld -> 31.5f
                else -> 15.2f
            }
        fun blockedAt(x: Float, z: Float): Boolean = actors.any { actor ->
            (actor.kind != 19 || !driving || actor !== drivingVehicle) &&
                actorBlocksPosition(x, z, actor, driving)
        }
        // Resolve axes separately: a wall blocks only the blocked component, allowing the
        // player to slide along it instead of becoming stuck at corners.
        val targetX = (playerX + moveX).coerceIn(-worldLimit, worldLimit)
        val targetZ = (playerZ + moveZ).coerceIn(-worldLimit, worldLimit)
        val resolvedX = if (targetX != playerX && !blockedAt(targetX, playerZ)) targetX else playerX
        val resolvedZ = if (targetZ != playerZ && !blockedAt(resolvedX, targetZ)) targetZ else playerZ
        if (resolvedX == playerX && resolvedZ == playerZ) return false
        val previousPlayerX = playerX
        val previousPlayerZ = playerZ
        playerX = resolvedX
        playerZ = resolvedZ
        // Track the actual movement heading on foot and in vehicles. Police pursuit
        // prediction uses this vector, so it must follow the car rather than stale foot input.
        val directionLength = sqrt(directionX * directionX + directionZ * directionZ).coerceAtLeast(0.001f)
        lastPlayerDirectionX = directionX / directionLength
        lastPlayerDirectionZ = directionZ / directionLength
        if (!driving) {
            lastPlayerMoveNanos = System.nanoTime()
        }
        if (driving) {
            drivingVehicle?.x = playerX
            drivingVehicle?.z = playerZ
        }
        if (cityWorld && !prologueComplete && prologueStage == 11 &&
            distance(playerX, playerZ, -13.0f, -15.0f) < 2.2f) {
            actors.removeAll { it.kind == 27 }
            actors.add(WorldActor(27, -2.2f, -1.0f, style = 6))
            actors.add(WorldActor(27, 0.0f, -1.0f, style = 5))
            actors.add(WorldActor(27, 2.2f, -1.0f, style = 4))
            actors.add(WorldActor(18, -2.2f, -2.3f, bankBox(0f, -0.30f, 0f, 0.75f, 0.25f, 0.22f)))
            prologueStage = 12
            playerX = 5.0f
            playerZ = -3.0f
            return true
        }
        // The rail crossing is completed by the moving train collision in updateWorldAi().
        // Contact with a foot enemy should stop the movement and apply a brief,
        // cooldown-limited hit instead of teleporting the player to the city spawn.
        val enemyHit = !driving && actors.any {
            it.kind == 3 && distance(playerX, playerZ, it.x, it.z) < 0.62f
        }
        if (enemyHit) {
            playerX = previousPlayerX
            playerZ = previousPlayerZ
            val hitNow = System.nanoTime()
            val policeFirefight = !prologueComplete && (prologueStage == 8 || prologueStage == 14)
            if (!policeFirefight && hitNow - lastEnemyContactNanos >= 1_000_000_000L) {
                lastEnemyContactNanos = hitNow
                val damage = if (wasCovering) 4 else 8
                health = (health - damage).coerceAtLeast(0)
                if (health == 0) {
                    // Preserve the encounter checkpoint and give the player room to recover.
                    health = 65
                    lastEnemyContactNanos = hitNow
                }
            }
            return true
        }
        var collectedCoins = 0
        var collectedKits = 0
        // Remove collected items through the iterator in one pass; avoid temporary
        // filtered lists and sets when the player walks through pickup clusters.
        val actorIterator = actors.iterator()
        while (actorIterator.hasNext()) {
            val actor = actorIterator.next()
            when {
                actor.kind == 2 && distance(playerX, playerZ, actor.x, actor.z) < 0.58f -> {
                    actorIterator.remove()
                    collectedCoins++
                }
                actor.kind == 25 && distance(playerX, playerZ, actor.x, actor.z) < 0.78f -> {
                    actorIterator.remove()
                    collectedKits++
                }
            }
        }
        if (collectedCoins > 0) {
            score += collectedCoins
            cash += collectedCoins * 100
            if (cityWorld && !prologueComplete && prologueStage == 3 && score >= coinTarget) {
                prologueStage = 4
                selectedHero = 2
                playerX = -1.7f
                playerZ = -2.0f
                actors.removeAll { (it.kind == 27 && it.style == 6) || it.kind == 3 }
                actors.add(WorldActor(27, 0f, -2.0f, style = 6))
                actors.add(WorldActor(3, 1.3f, -2.0f, style = 4))
            }
            // City pickups remain optional cash bonuses after the prologue.
        }
        if (collectedKits > 0) {
            medkitInventory = (medkitInventory + collectedKits).coerceAtMost(9)
        }

        // Optional city pickups do not control canonical story progression.
        return true
    }

    @Synchronized
    fun detonateCharge(): String {
        if (!playing || !cityWorld || prologueComplete) return "ТЕЛЕФОН ДОСТУПЕН ВО ВРЕМЯ ОГРАБЛЕНИЯ"
        if (prologueStage != 1) return "СЕЙЧАС НЕТ ПРИЧИНЫ ЗВОНИТЬ"
        if (!chargePlaced) return "ТРЕВОР ЕЩЁ НЕ УСТАНОВИЛ ЗАРЯД"
        if (trevorReturning) return "ПОДОЖДИ, ТРЕВОР ВОЗВРАЩАЕТСЯ К КОМАНДЕ"
        chargePlaced = false
        prologueStage = 3
        score = 0
        actors.removeAll { it.kind == 12 || it.kind == 31 }
        actors.add(WorldActor(2, -1.45f, -4.65f))
        actors.add(WorldActor(2, 0f, -4.4f))
        actors.add(WorldActor(2, 1.45f, -4.65f))
        return "МАЙКЛ ЗВОНИТ В DETONATE…\n\nВЗРЫВ! ДВЕРЬ ХРАНИЛИЩА ОТКРЫТА. ЗАБЕРИ ТРИ СУМКИ."
    }

    @Synchronized
    fun interactNearby(): String {
        if (!playing || !cityWorld) return "START CITY STORY FIRST"
        if (!prologueComplete) {
            when (prologueStage) {
                0 -> {
                    val brad = actors.firstOrNull { it.kind == 27 && it.style == 9 }
                    if (brad != null && distance(playerX, playerZ, brad.x, brad.z) < 2.5f) {
                        prologueStage = 1
                        chargePlaced = false
                        return "БРЭД: \"Заложники под контролем.\" / МАЙКЛ: \"Тревор, ставь заряд.\" / Тревор самостоятельно идёт к хранилищу."
                    }
                }
                1 -> return if (chargePlaced && !trevorReturning) "ТРЕВОР ВЕРНУЛСЯ — ОТКРОЙ PHONE И ВЫБЕРИ CONTACTS → DETONATE → CALL НА ТЕЛЕФОНЕ МАЙКЛА" else if (chargePlaced) "ТРЕВОР ВОЗВРАЩАЕТСЯ К КОМАНДЕ — ПОДОЖДИ" else "ТРЕВОР СТАВИТ ЗАРЯД — ПРОДОЛЖАЙ УПРАВЛЯТЬ МАЙКЛОМ"
                4 -> {
                    val michael = actors.firstOrNull { it.kind == 27 && it.style == 6 }
                    if (!actors.any { it.kind == 3 } && michael != null &&
                        distance(playerX, playerZ, michael.x, michael.z) < 2.6f) {
                        prologueStage = 13
                        // Preserve Trevor as a real world actor when Michael becomes controlled.
                        // This keeps hero switching reversible during the second bank firefight.
                        val trevorX = playerX
                        val trevorZ = playerZ
                        playerX = michael.x
                        playerZ = michael.z
                        actors.remove(michael)
                        actors.removeAll { it.kind == 27 && it.style == 7 }
                        actors.add(WorldActor(27, trevorX, trevorZ, style = 7))
                        selectedHero = 0
                        actors.add(WorldActor(6, 0f, 5.35f, bankBox(0f, 0.05f, 0f, 2.4f, 0.9f, 0.16f)))
                        return "МАЙКЛ: \"К выходу!\" / БРЭД: \"Я поставлю заряд на наружные ворота.\" БРЭД БЕЖИТ К ВОРОТАМ, МАЙКЛ И ТРЕВОР ПРИКРЫВАЮТ ЕГО."
                    }
                }
                13 -> {
                    if (actors.any { it.kind == 31 && it.z > 4.0f }) {
                        actors.removeAll { it.kind == 6 && it.z > 4.0f }
                        actors.removeAll { it.kind == 31 && it.z > 4.0f }
                        actors.add(WorldActor(3, -2.0f, 7.1f, style = 4))
                        actors.add(WorldActor(3, 0.0f, 7.8f, style = 5))
                        actors.add(WorldActor(3, 2.0f, 7.1f, style = 6))
                        actors.add(WorldActor(22, -3.2f, 9.0f))
                        actors.add(WorldActor(22, 3.2f, 9.0f))
                        prologueStage = 14
                        wantedLevel = 5
                        return "ВЗРЫВ! НАРУЖНЫЕ ВОРОТА ОТКРЫТЫ.\n\nПОЛИЦИЯ УЖЕ ЖДЁТ СНАРУЖИ — НАЧИНАЕТСЯ ПЕРЕСТРЕЛКА.\n\nЗАДАНИЕ: ОТБЕЙСЯ ОТ ПОЛИЦИИ. ПЕРЕКЛЮЧАЙСЯ МЕЖДУ МАЙКЛОМ И ТРЕВОРОМ."
                    }
                    return "БРЭД УСТАНАВЛИВАЕТ ВЗРЫВЧАТКУ НА ВОРОТАХ — ПРИКРЫВАЙ ЕГО."
                }
                14 -> {
                    if (!actors.any { it.kind == 3 }) {
                        prologueStage = 15
                        wantedLevel = 0
                        return "ПУТЬ ЧИСТ! КОМАНДА ПРОРЫВАЕТСЯ К МАШИНЕ.\n\nЗАДАНИЕ: ДОБЕРИСЬ ДО АВТОМОБИЛЯ ДЛЯ ПОБЕГА."
                    }
                    return "ПОЛИЦИЯ ПЕРЕКРЫВАЕТ ВЫХОД — УСТРАНИ ОСТАВШИХСЯ ОФИЦЕРОВ."
                }
                15 -> {
                    // The getaway objective is tied to its fixed mission spawn, not any nearby traffic car.
                    val car = actors.filter {
                        it.kind == 19 && distance(it.x, it.z, 0f, 7.2f) < 1.0f
                    }.minByOrNull { distance(playerX, playerZ, it.x, it.z) }
                    if (car != null && distance(playerX, playerZ, car.x, car.z) < 2.8f) {
                        prologueStage = 5
                        // Michael must take the driver seat even if the player finished
                        // the firefight as Trevor. Swap their world positions, not just labels.
                        if (selectedHero != 0) {
                            val michael = actors.firstOrNull { it.kind == 27 && it.style == 6 }
                            if (michael != null) {
                                val trevorX = playerX
                                val trevorZ = playerZ
                                // Place Michael beside the getaway car so the next
                                // DRIVE action can enter it without an extra detour.
                                playerX = car.x
                                playerZ = car.z
                                michael.x = trevorX
                                michael.z = trevorZ
                                michael.style = 7
                            }
                        }
                        selectedHero = 0
                        return "КОМАНДА ДОБРАЛАСЬ ДО МАШИНЫ. МАЙКЛ САДИТСЯ ЗА РУЛЬ.\n\nЗАДАНИЕ: НАЖМИ DRIVE, ЧТОБЫ НАЧАТЬ ПОГОНЮ."
                    }
                    return "ПРОДВИГАЙСЯ К МАШИНЕ ДЛЯ ПОБЕГА."
                }
                8 -> {
                    val brad = actors.firstOrNull { it.kind == 27 && it.style == 9 }
                    if (!actors.any { it.kind == 3 } && brad != null &&
                        distance(playerX, playerZ, brad.x, brad.z) < 3.0f) {
                        val michael = actors.firstOrNull { it.kind == 27 && it.style == 6 }
                        val bradX = brad.x
                        val bradZ = brad.z
                        val michaelX = michael?.x ?: -1.45f
                        val michaelZ = michael?.z ?: -11.2f

                        // Dave enters from the perimeter; the fatal shot is a timed story beat.
                        val daveX = 7.2f
                        val daveZ = -13.1f
                        actors.add(WorldActor(27, daveX, daveZ, style = 5))
                        val pistol = mergeCityMeshes(
                            bankBox(0f, 0.26f, 0.18f, 0.075f, 0.075f, 0.30f),
                            bankBox(0f, 0.18f, 0.34f, 0.065f, 0.12f, 0.09f)
                        )
                        actors.add(WorldActor(30, daveX, daveZ, pistol))
                        ambushStartNanos = System.nanoTime()
                        ambushResolved = false
                        prologueStage = 9
                        return "ЗАСАДА ФИБ! ДЭЙВ НОРТОН ВЫХОДИТ ИЗ-ЗА ПОЛИЦЕЙСКОГО КОРДОНА И ПОДНИМАЕТ ОРУЖИЕ.\n\nТРЕВОР: \"ЭЙ! КТО ТАМ?!\"\n\nЗАДАНИЕ: СМОТРИ, ЧТО ПРОИЗОЙДЁТ."
                    }
                }
                9 -> {
                    val bradBody = actors.firstOrNull { it.kind == 29 && it.style == 9 }
                    if (ambushResolved && bradBody != null && distance(playerX, playerZ, bradBody.x, bradBody.z) < 2.7f) {
                        actors.removeAll { it.kind == 3 || it.kind == 22 || it.kind == 29 || it.kind == 34 || it.kind == 35 }
                        actors.add(WorldActor(27, 5.1f, -13.0f, style = 4))
                        prologueStage = 10
                        playerX = 3.35f
                        playerZ = -13.2f
                        selectedHero = 2
                        return "ТРЕВОР: \"БРЭД! МАЙКЛ!\"\n\nПОЛИЦИЯ ПРИБЛИЖАЕТСЯ. ТРЕВОР ХВАТАЕТ ЗАЛОЖНИЦУ, ЧТОБЫ ПРОРВАТЬСЯ ЧЕРЕЗ КОРДОН.\n\nЗАДАНИЕ: ПОДОЙДИ К ЗАЛОЖНИЦЕ."
                    }
                }
                10 -> {
                    val hostage = actors.firstOrNull { it.kind == 27 && it.style == 4 }
                    if (hostage != null && distance(playerX, playerZ, hostage.x, hostage.z) < 2.8f) {
                        actors.remove(hostage)
                        prologueStage = 11
                        playerX = 5.1f
                        playerZ = -13.0f
                        return "ТРЕВОР ОТПУСКАЕТ ЗАЛОЖНИЦУ И БРОСАЕТСЯ БЕЖАТЬ ЧЕРЕЗ СНЕЖНОЕ ПОЛЕ.\n\nЗАДАНИЕ: УБЕГИ ОТ ПОЛИЦИИ И ДОБЕРИСЬ ДО КРАЯ СНЕЖНОЙ МЕСТНОСТИ."
                    }
                }
                12 -> {
                    val hiddenMichael = actors.firstOrNull { it.kind == 27 && it.style == 6 }
                    if (hiddenMichael != null && distance(playerX, playerZ, hiddenMichael.x, hiddenMichael.z) < 3.4f) {
                        val reward = cash + 500
                        buildCityKit(false)
                        cash = reward
                        prologueComplete = true
                        prologueStage = 13
                        missionStage = 0
                        selectedHero = 1
                        score = 0
                        coinTarget = 8
                        wantedLevel = 0
                        playing = true
                        return "МАЙКЛ ЖИВ И НАБЛЮДАЕТ ЗА СОБСТВЕННЫМИ ПОХОРОНАМИ.\n\nТАЙНА ЕГО СДЕЛКИ С ФБР ОСТАЁТСЯ СКРЫТОЙ ОТ ТРЕВОРА.\n\nДЕВЯТЬ ЛЕТ СПУСТЯ — ЛОС-САНТОС.\n\nФРАНКЛИН И ЛАМАР"
                    }
                }
            }
            return when (prologueStage) {
                0 -> "ПОДОЙДИ К БРЭДУ И ПРОВЕРЬ ЗАЛОЖНИКОВ"
                1 -> if (chargePlaced) "МАЙКЛ: ОТКРОЙ PHONE И ВЫБЕРИ CONTACTS → DETONATE → CALL" else "ТРЕВОР СТАВИТ ЗАРЯД — ПОДОЖДИ"
                4 -> if (actors.any { it.kind == 3 }) "УСТРАНИ ОХРАННИКА КНОПКОЙ FIRE" else "ПОДОЙДИ К МАЙКЛУ"
                13 -> "ПРИКРЫВАЙ БРЭДА, ПОКА ОН УСТАНАВЛИВАЕТ ЗАРЯД НА ВОРОТАХ"
                14 -> "ПЕРЕСТРЕЛКА У БАНКА: ОТСТРЕЛИ ПОЛИЦЕЙСКИХ"
                15 -> "ДОБЕРИСЬ ДО АВТОМОБИЛЯ ДЛЯ ПОБЕГА"
                8 -> if (actors.any { it.kind == 3 }) "ПЕРЕСТРЕЛКА: УСТРАНИ ПОЛИЦЕЙСКИХ ЗА ТРЕВОРА" else "ПОДОЙДИ К БРЭДУ"
                9 -> if (ambushResolved) "БРЭД ПОГИБ. ПОДОЙДИ К ЕГО ТЕЛУ" else "ДЭЙВ НОРТОН ПРИБЛИЖАЕТСЯ — ЗАСАДА ФИБ"
                10 -> "ПОДОЙДИ К ЗАЛОЖНИЦЕ, ЧТОБЫ ТРЕВОР МОГ ПРОРВАТЬСЯ ЧЕРЕЗ ПОЛИЦЕЙСКИЙ КОРДОН"
                11 -> "УБЕГИ ЧЕРЕЗ СНЕЖНОЕ ПОЛЕ И ДОБЕРИСЬ ДО КРАЯ МЕСТНОСТИ"
                12 -> "ПОХОРОНЫ МАЙКЛА ТАУНЛИ: НАЙДИ МАЙКЛА, КОТОРЫЙ ТАЙНО НАБЛЮДАЕТ ЗА ЦЕРЕМОНИЕЙ"
                else -> "СЛЕДУЙ ТЕКУЩЕЙ ЦЕЛИ"
            }
        }
        if (missionStage == 7) {
            val simeon = actors.firstOrNull { it.kind == 27 && it.style == 12 }
            if (simeon != null && distance(playerX, playerZ, simeon.x, simeon.z) < 2.5f) {
                missionStage = 8
                val suv = mergeCityMeshes(
                    bankBox(0f, -0.36f, 0f, 0.84f, 0.34f, 1.38f),
                    bankBox(0f, -0.05f, -0.12f, 0.52f, 0.31f, 0.72f),
                    bankBox(0f, 0.13f, -0.12f, 0.50f, 0.045f, 0.16f)
                )
                actors.removeAll { it.kind == 19 && it.style == 12 }
                actors.add(WorldActor(19, 12.0f, -10.5f, suv, paint = 2, style = 12))
                return "СИМЕОН: \"Заберёшь внедорожник у дома Де Санта. Не задавай вопросов.\" / ФРАНКЛИН: \"Я просто заберу машину.\" / МИССИЯ 3 — СЛОЖНОСТИ"
            }
        }
        if (missionStage == 9) {
            val simeon = actors.firstOrNull { it.kind == 27 && it.style == 12 }
            if (simeon != null && distance(playerX, playerZ, simeon.x, simeon.z) < 2.5f) {
                missionStage = 10
                cash += 1200
                // Detach the returned SUV cleanly so the player is not left driving
                // an actor that has just been removed from the world.
                driving = false
                drivingVehicle = null
                actors.removeAll { it.kind == 19 && it.style == 12 }
                return "СИМЕОН: \"Это была моя сделка!\" / ФРАНКЛИН: \"Тогда разбирайся с владельцем сам.\" / CASH +1200 / СЛОЖНОСТИ ЗАВЕРШЕНЫ"
            }
        }
        if (missionStage == 0) {
            val lamar = actors.firstOrNull { it.kind == 27 && it.style == 10 }
            if (lamar != null && distance(playerX, playerZ, lamar.x, lamar.z) < 2.4f) {
                missionStage = 1
                return "ЛАМАР: \"Йо, Фрэнк! Пошли за тачкой.\" / ФРАНКЛИН: \"Давай быстро и без шума.\""
            }
        }
        if (missionStage == 3 || missionStage == 5) {
            val lamar = actors.firstOrNull { it.kind == 27 && it.style == 10 }
            if (lamar != null && distance(playerX, playerZ, lamar.x, lamar.z) < 2.25f) {
                when (missionStage) {
                    3 -> {
                        missionStage = 4
                        val repossessionBike = mergeCityMeshes(
                            bankBox(0f, -0.18f, 0f, 0.16f, 0.16f, 0.78f),
                            bankBox(0f, 0.02f, -0.18f, 0.34f, 0.08f, 0.26f),
                            bankBox(0f, 0.12f, 0.38f, 0.12f, 0.28f, 0.12f),
                            bankBox(0f, 0.20f, -0.42f, 0.10f, 0.20f, 0.10f),
                            bankBox(-0.22f, 0.12f, 0.48f, 0.34f, 0.035f, 0.035f)
                        )
                        actors.removeAll { it.kind == 19 && it.style == 11 }
                        actors.add(WorldActor(19, -11.5f, -8.5f, repossessionBike, paint = 1, style = 11))
                        return "ЛАМАР: \"Есть ещё один мотоцикл, который нужно вернуть владельцу. Забери его и приезжай обратно.\" / МИССИЯ 2 — ВОЗВРАЩЕНИЕ УГНАННОГО"
                    }
                    5 -> {
                        missionStage = 6
                        cash += 800
                        actors.removeAll { it.kind == 19 && it.style == 11 }
                        return "ЛАМАР: \"Отлично, мотоцикл на месте. Вот твоя оплата. Дальше будет сложнее.\" / CASH +800 / ВОЗВРАЩЕНИЕ УГНАННОГО ЗАВЕРШЕНО"
                    }
                }
            }
        }
        return "NO STORY CHARACTER CLOSE ENOUGH"
    }

    @Synchronized
    fun heroChoices(): Array<Pair<String, Int>> = when {
        prologueComplete -> arrayOf(
            "Michael De Santa" to 0,
            "Franklin Clinton" to 1,
            "Trevor Philips" to 2
        )
        prologueStage in setOf(8, 13, 14, 15) -> arrayOf(
            "Michael De Santa" to 0,
            "Trevor Philips" to 2
        )
        selectedHero == 2 -> arrayOf("Trevor Philips" to 2)
        else -> arrayOf("Michael De Santa" to 0)
    }

    @Synchronized
    fun selectHero(hero: Int): String {
        if (!cityWorld) return "OPEN CITY WORLD FIRST"
        if (hero !in 0..2) return "UNKNOWN HERO"
        if (hero == selectedHero) return "ALREADY PLAYING AS " + heroName()
        if (driving) return "EXIT VEHICLE BEFORE SWITCHING HEROES"

        val allowed = prologueComplete ||
            (prologueStage in setOf(8, 13, 14, 15) && hero in setOf(0, 2))
        if (!allowed) return "HERO SWITCHING IS NOT AVAILABLE IN THIS STORY SCENE"

        val targetStyle = when (hero) {
            0 -> 6 // Michael
            1 -> 8 // Franklin
            else -> 7 // Trevor
        }
        val target = actors.asSequence()
            .filter { it.kind == 27 && it.style == targetStyle }
            .minByOrNull { distance(playerX, playerZ, it.x, it.z) }
            ?: return "THIS CHARACTER IS NOT AVAILABLE IN THE CURRENT SCENE"

        // Exchange the player position with the chosen protagonist's world position.
        // This keeps both heroes in the world and makes switching reversible.
        val oldX = playerX
        val oldZ = playerZ
        playerX = target.x
        playerZ = target.z
        target.x = oldX
        target.z = oldZ
        target.style = selectedHeroStyle()
        selectedHero = hero
        covering = false
        sprinting = false
        lastPlayerDirectionX = 0f
        lastPlayerDirectionZ = 0f
        return "PLAYING AS " + heroName()
    }

    private fun selectedHeroStyle(): Int = when (selectedHero) {
        0 -> 6 // Michael
        2 -> 7 // Trevor
        else -> 8 // Franklin
    }

    @Synchronized
    fun heroName(): String = when (selectedHero) {
        0 -> "MICHAEL"
        2 -> "TREVOR"
        else -> "FRANKLIN"
    }



    private fun distance(ax: Float, az: Float, bx: Float, bz: Float): Float {
        val dx = ax - bx
        val dz = az - bz
        return sqrt(dx * dx + dz * dz)
    }

    private fun actorBlocksPosition(
        x: Float,
        z: Float,
        actor: WorldActor,
        vehicleMode: Boolean
    ): Boolean = when (actor.kind) {
        1 -> distance(x, z, actor.x, actor.z) < if (vehicleMode) 1.05f else 0.68f
        6, 7, 8, 11, 12 -> {
            val bounds = actor.collisionBounds
            if (bounds != null) {
                val clearance = if (vehicleMode) 0.52f else 0.30f
                x > actor.x + bounds[0] - clearance &&
                    x < actor.x + bounds[1] + clearance &&
                    z > actor.z + bounds[2] - clearance &&
                    z < actor.z + bounds[3] + clearance
            } else {
                distance(x, z, actor.x, actor.z) < if (vehicleMode) 1.65f else 1.15f
            }
        }
        4, 17 -> {
            val (halfWidth, halfDepth) = actor.collisionHalfExtents
            if (halfWidth > 0.001f && halfDepth > 0.001f) {
                val clearance = if (vehicleMode) 0.52f else 0.30f
                kotlin.math.abs(x - actor.x) < halfWidth + clearance &&
                    kotlin.math.abs(z - actor.z) < halfDepth + clearance
            } else {
                distance(x, z, actor.x, actor.z) < if (vehicleMode) 1.65f else 1.45f
            }
        }
        19, 22, 24, 34 -> {
            val (meshWidth, meshDepth) = actor.collisionHalfExtents
            if (meshWidth > 0.001f && meshDepth > 0.001f) {
                // Cross-street traffic is rendered quarter-turned; swap its bounds
                // to keep collision shape aligned with the visible car.
                val isCrossStreetTraffic = actor.kind == 24 && actor.style in 2..3
                val halfWidth = if (isCrossStreetTraffic) meshDepth else meshWidth
                val halfDepth = if (isCrossStreetTraffic) meshWidth else meshDepth
                val clearance = if (vehicleMode) 0.52f else 0.30f
                kotlin.math.abs(x - actor.x) < halfWidth + clearance &&
                    kotlin.math.abs(z - actor.z) < halfDepth + clearance
            } else {
                val fallback = when (actor.kind) {
                    19 -> if (vehicleMode) 1.65f else 0.95f
                    22, 24 -> if (vehicleMode) 1.55f else 1.05f
                    else -> 1.05f
                }
                distance(x, z, actor.x, actor.z) < fallback
            }
        }
        21 -> distance(x, z, actor.x, actor.z) < if (vehicleMode) 0.85f else 0.52f
        23 -> distance(x, z, actor.x, actor.z) < if (vehicleMode) 0.95f else 0.62f
        else -> false
    }

    @Synchronized
    fun save(): String {
        val array = JSONArray()
        actors.forEach { actor ->
            val item = JSONObject()
                .put("kind", actor.kind)
                .put("x", actor.x.toDouble())
                .put("z", actor.z.toDouble())
                .put("paint", actor.paint)
                .put("style", actor.style)
            actor.mesh?.let { values ->
                val meshArray = JSONArray()
                values.forEach { meshArray.put(it.toDouble()) }
                item.put("mesh", meshArray)
            }
            array.put(item)
        }
        return JSONObject()
            .put("actors", array)
            .put("playerX", playerX.toDouble())
            .put("playerZ", playerZ.toDouble())
            .put("coinTarget", coinTarget)
            .put("health", health)
            .put("wantedLevel", wantedLevel)
            .put("score", score)
            .put("medkits", medkitInventory)
            .put("sprinting", sprinting)
            .put("bright", bright)
            .put("cameraAngleX", angleX.toDouble())
            .put("cameraAngleY", angleY.toDouble())
            .put("missionStage", missionStage)
            .put("prologueStage", prologueStage.coerceIn(0, 15))
            .put("chargePlaced", chargePlaced)
            .put("trevorReturning", trevorReturning)
            .put("ambushResolved", ambushResolved)
            .put("prologueComplete", prologueComplete)
.put("storyVersion", 14)
            .put("selectedHero", selectedHero)
            .put("cash", cash)
            .put("magazineAmmo", magazineAmmo)
            .put("reserveAmmo", reserveAmmo)
            .put("playing", playing)
            .put("driving", driving && drivingVehicle != null)
            .put("cityExpansionVersion", cityExpansionVersion)
            .put("worldMode", if (cityWorld) "city" else "custom")
            .toString()
    }

    @Synchronized
    fun load(data: String) {
        try {
            // Saved projects may contain imported geometry. Bound every untrusted collection
            // before allocating arrays so a damaged/hand-edited save cannot exhaust phone RAM.
            require(data.length <= MAX_SAVED_LEVEL_BYTES) { "Save file is too large" }
            val root = JSONObject(data)
            val array = root.getJSONArray("actors")
            require(array.length() <= MAX_WORLD_ACTORS) { "Save contains too many objects" }

            actors.clear()
            synchronized(meshBuffers) { meshBuffers.clear() }
            var totalMeshFloats = 0
            for (i in 0 until array.length()) {
                val item = array.getJSONObject(i)
                val actorX = item.optDouble("x", 0.0)
                val actorZ = item.optDouble("z", 0.0)
                // Ignore invalid placements rather than poisoning the complete scene matrix.
                if (!actorX.isFinite() || !actorZ.isFinite() ||
                    kotlin.math.abs(actorX) > 10_000.0 || kotlin.math.abs(actorZ) > 10_000.0) {
                    continue
                }

                var mesh: FloatArray? = null
                val meshJson = item.optJSONArray("mesh")
                if (meshJson != null) {
                    val meshLength = meshJson.length()
                    require(meshLength <= MAX_ACTOR_MESH_FLOATS) { "Object mesh is too large" }
                    require(meshLength % 3 == 0) { "Object mesh has incomplete vertices" }
                    totalMeshFloats += meshLength
                    require(totalMeshFloats <= MAX_TOTAL_MESH_FLOATS) { "Saved geometry exceeds memory limit" }
                    mesh = FloatArray(meshLength) { index ->
                        val component = meshJson.getDouble(index)
                        require(component.isFinite() && kotlin.math.abs(component) <= 10_000.0) {
                            "Object mesh contains invalid coordinates"
                        }
                        component.toFloat()
                    }
                }
                val kind = item.optInt("kind", 1).coerceIn(1, 37)
                val paint = item.optInt("paint", 0).coerceIn(0, 4)
                val style = item.optInt("style", 0).coerceIn(0, 12)
                // Older saves stored all bank wall/counter boxes in one mesh. Split
                // those known box streams on load so their collision bounds stay exact.
                val canSplitBankBoxes = mesh != null &&
                    kind in setOf(6, 7, 8, 11, 12) &&
                    mesh.size > BANK_BOX_FLOATS &&
                    mesh.size % BANK_BOX_FLOATS == 0
                val bankBoxCount = if (canSplitBankBoxes) mesh!!.size / BANK_BOX_FLOATS else 0
                if (bankBoxCount > 0 && actors.size + bankBoxCount <= MAX_WORLD_ACTORS) {
                    for (boxIndex in 0 until bankBoxCount) {
                        val start = boxIndex * BANK_BOX_FLOATS
                        actors.add(WorldActor(
                            kind, actorX.toFloat(), actorZ.toFloat(),
                            mesh!!.copyOfRange(start, start + BANK_BOX_FLOATS), paint, style
                        ))
                    }
                } else {
                    actors.add(WorldActor(
                        kind, actorX.toFloat(), actorZ.toFloat(), mesh, paint, style
                    ))
                }
            }
            if (actors.isEmpty()) {
                if (root.optString("worldMode", "custom") == "city") startCityGame()
                else resetLevelData()
                return
            }

            val savedPlayerX = root.optDouble("playerX", 0.0)
            val savedPlayerZ = root.optDouble("playerZ", 1.8)
            require(savedPlayerX.isFinite() && savedPlayerZ.isFinite() &&
                kotlin.math.abs(savedPlayerX) <= 1_000.0 && kotlin.math.abs(savedPlayerZ) <= 1_000.0) {
                "Saved player position is invalid"
            }
            playerX = savedPlayerX.toFloat()
            playerZ = savedPlayerZ.toFloat()
            coinTarget = root.optInt("coinTarget", actors.count { it.kind == 2 }).coerceIn(0, 100_000)
            cityWorld = root.optString("worldMode", "custom") == "city"
            cityExpansionVersion = root.optInt("cityExpansionVersion", 0).coerceIn(0, 4)
            if (cityWorld) {
                // Older saves did not distinguish the mission garage from shop awnings.
                actors.filter {
                    it.kind == 26 && it.style == 0 &&
                        distance(it.x, it.z, 2.8f, -12.0f) < 0.5f
                }.forEach { it.style = 1 }
            }
            health = root.optInt("health", 100).coerceIn(1, 100)
            wantedLevel = root.optInt("wantedLevel", 0).coerceIn(0, 5)
            score = root.optInt("score", 0).coerceIn(0, 1_000_000)
            medkitInventory = root.optInt("medkits", 0).coerceIn(0, 9)
            sprinting = root.optBoolean("sprinting", false)
            bright = root.optBoolean("bright", true)
            val savedCameraX = root.optDouble("cameraAngleX", -25.0)
            val savedCameraY = root.optDouble("cameraAngleY", 25.0)
            angleX = if (savedCameraX.isFinite() && kotlin.math.abs(savedCameraX) <= 360.0) {
                savedCameraX.toFloat().coerceIn(-78f, 35f)
            } else -25f
            angleY = if (savedCameraY.isFinite() && kotlin.math.abs(savedCameraY) <= 36_000.0) {
                savedCameraY.toFloat() % 360f
            } else 25f
            missionStage = root.optInt("missionStage", 0).coerceIn(0, 10)
            prologueComplete = root.optBoolean("prologueComplete", false)
            val savedStoryVersion = root.optInt("storyVersion", 0)
            if (cityWorld && prologueComplete && savedStoryVersion < 11) {
                // Remove the rejected family branch but preserve the completed delivery.
                if (missionStage > 12) missionStage = 12
                actors.removeAll { actor ->
                    (actor.kind == 27 && actor.style == 0 &&
                        distance(actor.x, actor.z, -24f, -19f) < 2.0f) ||
                        (actor.kind == 26 && (actor.style == 2 || actor.style == 3) &&
                            (distance(actor.x, actor.z, -24f, -19f) < 2.0f ||
                                distance(actor.x, actor.z, 1.55f, 5.05f) < 2.0f)) ||
                        (actor.kind == 4 && actor.style == 9 &&
                            distance(actor.x, actor.z, 0f, -24.5f) < 2.0f) ||
                        (actor.kind == 3 && actor.style == 10 &&
                            distance(actor.x, actor.z, 0f, -23.2f) < 3.0f) ||
                        (actor.kind == 27 && actor.style == 4 &&
                            distance(actor.x, actor.z, 1.4f, 22.8f) < 2.0f)
                }
            }
            if (cityWorld && prologueComplete && missionStage == 4) {
                // Before style 11 was preserved by the loader, old saves downgraded the bike
                // to style 10. Remove only that known spawn-point duplicate before recovery.
                actors.removeAll {
                    it.kind == 19 && it.style == 10 &&
                        distance(it.x, it.z, -11.5f, -8.5f) < 0.75f
                }
            }
            if (cityWorld && prologueComplete && missionStage == 4 &&
                actors.none { it.kind == 19 && it.style == 11 }) {
                // Restore the repossession target for older saves stranded in the removed pickup quest.
                val repossessionBike = mergeCityMeshes(
                    bankBox(0f, -0.18f, 0f, 0.16f, 0.16f, 0.78f),
                    bankBox(0f, 0.02f, -0.18f, 0.34f, 0.08f, 0.26f),
                    bankBox(0f, 0.12f, 0.38f, 0.12f, 0.28f, 0.12f),
                    bankBox(0f, 0.20f, -0.42f, 0.10f, 0.20f, 0.10f),
                    bankBox(-0.22f, 0.12f, 0.48f, 0.34f, 0.035f, 0.035f)
                )
                actors.add(WorldActor(19, -11.5f, -8.5f, repossessionBike, paint = 1, style = 11))
            }
            if (cityWorld && prologueComplete) {
                // Older city saves stored two traffic cars without route IDs. Give the
                // second car its opposing route and add any missing cross-street streams.
                val savedTraffic = actors.filter { it.kind == 24 }
                if (savedTraffic.size == 2 && savedTraffic.all { it.style == 0 }) {
                    savedTraffic[1].style = 1
                }
                val trafficMesh = savedTraffic.firstOrNull { it.mesh != null }?.mesh
                if (trafficMesh != null) {
                    val routesPresent = savedTraffic.map { it.style }.toMutableSet()
                    val routeStarts = listOf(
                        Triple(0, -1.05f, -7.0f),
                        Triple(1, 1.05f, 7.0f),
                        Triple(2, -7.0f, 1.05f),
                        Triple(3, 7.0f, -1.05f)
                    )
                    routeStarts.forEach { (route, startX, startZ) ->
                        if (route !in routesPresent) {
                            actors.add(WorldActor(24, startX, startZ, trafficMesh.copyOf(), style = route))
                        }
                    }
                }
            }
            prologueStage = root.optInt("prologueStage", 0).coerceIn(0, 15)
            chargePlaced = root.optBoolean("chargePlaced", false)
            trevorReturning = root.optBoolean("trevorReturning", false)
            ambushResolved = root.optBoolean("ambushResolved", false)
            ambushStartNanos = 0L
            selectedHero = root.optInt("selectedHero", 0).coerceIn(0, 2)
            cash = root.optInt("cash", 300).coerceIn(0, 1_000_000_000)
            magazineAmmo = root.optInt("magazineAmmo", 12).coerceIn(0, 12)
            reserveAmmo = root.optInt("reserveAmmo", 60).coerceIn(0, 240)
            if (cityWorld && root.optInt("storyVersion", 0) < 4) {
                val oldCash = cash
                val oldHealth = health
                val oldMedkits = medkitInventory
                buildNorthYanktonPrologue()
                cash = oldCash
                health = oldHealth
                medkitInventory = oldMedkits
                playing = true
                return
            }
            if (cityWorld && !prologueComplete) {
                actors.removeAll { it.kind == 27 && it.style == 10 }
                if (actors.none { it.kind == 27 && it.style == 9 }) actors.add(WorldActor(27, 1.55f, 0.75f, style = 9))
                if (actors.none { it.kind == 27 && it.style == 7 }) actors.add(WorldActor(27, -1.55f, 0.75f, style = 7))

                // Recover only the actors required by the saved North Yankton checkpoint.
                // This prevents a partial actor list from leaving a mission permanently stuck.
                when (prologueStage) {
                    3 -> {
                        val bagSpawns = arrayOf(-1.45f to -4.65f, 0f to -4.4f, 1.45f to -4.65f)
                        bagSpawns.forEach { (x, z) ->
                            if (actors.none { it.kind == 2 && distance(it.x, it.z, x, z) < 0.45f }) {
                                actors.add(WorldActor(2, x, z))
                            }
                        }
                    }
                    4 -> {
                        if (actors.none { it.kind == 27 && it.style == 6 }) {
                            actors.add(WorldActor(27, 0f, -2.0f, style = 6))
                        }
                        if (actors.none { it.kind == 3 }) {
                            actors.add(WorldActor(3, 1.3f, -2.0f, style = 4))
                        }
                    }
                    8 -> {
                        if (actors.none { it.kind == 27 && it.style == 9 }) {
                            actors.add(WorldActor(27, 3.35f, -13.2f, style = 9))
                        }
                        if (actors.none { it.kind == 27 && it.style == 6 }) {
                            actors.add(WorldActor(27, -1.45f, -11.2f, style = 6))
                        }
                        if (actors.none { it.kind == 3 }) {
                            actors.add(WorldActor(3, -1.8f, -8.0f, style = 4))
                            actors.add(WorldActor(3, 1.8f, -8.1f, style = 5))
                        }
                        if (actors.none { it.kind == 22 }) {
                            actors.add(WorldActor(22, -3.2f, 9.0f))
                            actors.add(WorldActor(22, 3.2f, 9.0f))
                        }
                    }
                    10 -> if (actors.none { it.kind == 27 && it.style == 4 }) {
                        actors.add(WorldActor(27, 5.1f, -13.0f, style = 4))
                    }
                    12 -> if (actors.none { it.kind == 27 && it.style == 6 }) {
                        actors.add(WorldActor(27, -2.2f, -1.0f, style = 6))
                    }
                    13 -> if (actors.none { it.kind == 6 && it.z > 4.0f }) {
                        actors.add(WorldActor(6, 0f, 5.35f, bankBox(0f, 0.05f, 0f, 2.4f, 0.9f, 0.16f)))
                    }
                    14 -> {
                        if (actors.none { it.kind == 3 }) {
                            actors.add(WorldActor(3, -2.0f, 7.1f, style = 4))
                            actors.add(WorldActor(3, 0.0f, 7.8f, style = 5))
                            actors.add(WorldActor(3, 2.0f, 7.1f, style = 6))
                        }
                        // Recover police independently: a save may retain enemies but lose police actors.
                        if (actors.none { it.kind == 22 }) {
                            actors.add(WorldActor(22, -3.2f, 9.0f))
                            actors.add(WorldActor(22, 3.2f, 9.0f))
                        }
                    }
                    5, 15 -> if (actors.none {
                        it.kind == 19 && distance(it.x, it.z, 0f, 7.2f) < 1.0f
                    }) {
                        // Other saved traffic cars must not hide a missing mission getaway car.
                        addCityCar(0f, 7.2f)
                        actors.last().paint = 3
                    }
                }
            } else if (cityWorld && actors.none { it.kind == 27 && it.style == 10 }) {
                actors.add(WorldActor(27, 1.55f, 5.05f, style = 10))
            }
            if (cityWorld && prologueComplete) {
                // Remove Brad from older saves; he only appears in the North Yankton prologue.
                actors.removeAll { it.kind == 27 && it.style == 9 }
                if (actors.none { it.kind == 27 && it.style == 10 }) {
                    actors.add(WorldActor(27, 1.55f, 5.05f, style = 10))
                }
                // Restore missing inactive protagonists in older saves without moving
                // the currently controlled hero or overwriting saved character locations.
                val heroDefaults = listOf(
                    Triple(0, 6, -10.5f to -10.5f),
                    Triple(1, 8, 0.15f to 5.2f),
                    Triple(2, 7, 10.5f to 10.5f)
                )
                heroDefaults.filter { it.first != selectedHero }.forEach { (hero, style, position) ->
                    if (actors.none { it.kind == 27 && it.style == style }) {
                        actors.add(WorldActor(27, position.first, position.second, style = style))
                    }
                }
                // Restore the active Complications contact and marked SUV if an older
                // or interrupted save lost either mission actor.
                if (missionStage in 6..9 && actors.none { it.kind == 27 && it.style == 12 }) {
                    actors.add(WorldActor(27, -1.55f, 5.05f, style = 12))
                }
                if (missionStage in 8..9) {
                    // Older saves downgraded the marked SUV's style 12 to 10. Remove
                    // only the duplicate at its fixed mission spawn before restoring it.
                    actors.removeAll {
                        it.kind == 19 && it.style == 10 &&
                            distance(it.x, it.z, 12.0f, -10.5f) < 0.75f
                    }
                }
                if (missionStage in 8..9 && actors.none { it.kind == 19 && it.style == 12 }) {
                    val suv = mergeCityMeshes(
                        bankBox(0f, -0.36f, 0f, 0.84f, 0.34f, 1.38f),
                        bankBox(0f, -0.05f, -0.12f, 0.52f, 0.31f, 0.72f),
                        bankBox(0f, 0.13f, -0.12f, 0.50f, 0.045f, 0.16f)
                    )
                    actors.add(WorldActor(19, 12.0f, -10.5f, suv, paint = 2, style = 12))
                }
            }
            // Add only newer district content; older assets already saved in the city remain untouched.
            if (cityWorld && prologueComplete && cityExpansionVersion < 4) {
                val previousExpansionVersion = cityExpansionVersion
                if (applyCityExpansionPack()) {
                    addCityExpansionRewards(previousExpansionVersion, cityExpansionVersion)
                }
            }
            wantedEscapeStartNanos = 0L
            lastPlayerDirectionX = 0f
            lastPlayerDirectionZ = 0f
            covering = false
            val restorePlaying = root.optBoolean("playing", false) && cityWorld
            val restoredVehicle = if (restorePlaying && root.optBoolean("driving", false)) {
                actors.filter { it.kind == 19 }
                    .minByOrNull { distance(playerX, playerZ, it.x, it.z) }
                    ?.takeIf { distance(playerX, playerZ, it.x, it.z) < 0.75f }
            } else null
            drivingVehicle = restoredVehicle
            driving = restoredVehicle != null
            // Older saves could retain sprint after entering a vehicle; migrate that stale state.
            if (root.optBoolean("driving", false)) sprinting = false
            restoredVehicle?.let { vehicle ->
                // Keep the player anchored to the saved vehicle so collision checks
                // do not leave the on-foot character trapped inside its own car.
                playerX = vehicle.x
                playerZ = vehicle.z
            }
            playing = restorePlaying
        } catch (_: Exception) {
            // A damaged campaign save must never strand the player in the level editor.
            // If its metadata still identifies a city save, restart the story safely.
            // A truncated JSON document may fail to parse even though its leading
            // metadata still identifies it as a city campaign. Inspect those markers
            // before falling back to the editor so damaged story saves restart safely.
            val rawCampaignMarker =
                (data.contains("\"worldMode\"") && data.contains("\"city\"")) ||
                    (data.contains("\"prologueComplete\"") && data.contains("true"))
            val shouldRecoverCampaign = rawCampaignMarker ||
                runCatching {
                    JSONObject(data).optString("worldMode", "custom") == "city"
                }.getOrDefault(false)
            if (shouldRecoverCampaign) startCityGame() else resetLevelData()
        }
    }

    @Synchronized
    fun importObj(source: String): Boolean {
        // Keep malformed or extremely large OBJ files from exhausting phone memory.
        if (source.length > 2_000_000 || actors.size >= MAX_WORLD_ACTORS) return false
        val vertices = mutableListOf<FloatArray>()
        val triangles = mutableListOf<FloatArray>()
        source.lineSequence().forEach { rawLine ->
            val line = rawLine.trim()
            if (line.startsWith("v ")) {
                if (vertices.size >= 20_000) return false
                val parts = line.split(Regex("\\s+"))
                if (parts.size >= 4) {
                    val x = parts[1].toFloatOrNull()
                    val y = parts[2].toFloatOrNull()
                    val z = parts[3].toFloatOrNull()
                    if (x != null && y != null && z != null &&
                        x.isFinite() && y.isFinite() && z.isFinite() &&
                        kotlin.math.abs(x) <= 10_000f &&
                        kotlin.math.abs(y) <= 10_000f &&
                        kotlin.math.abs(z) <= 10_000f) {
                        // Keep imported coordinates inside the same safe bounds used by
                        // save loading; extreme finite values can still overflow centering.
                        vertices.add(floatArrayOf(x, y, z))
                    }
                }
            } else if (line.startsWith("f ")) {
                val parts = line.split(Regex("\\s+"))
                val indices = mutableListOf<Int>()
                // OBJ permits inline comments after face data. Ignore the comment,
                // but validate every actual face index so malformed geometry is rejected.
                val faceTokens = parts.drop(1).takeWhile { !it.startsWith("#") }
                // OBJ faces must not be partially triangulated: silently skipping a
                // bad index can connect unrelated vertices and create broken geometry.
                if (faceTokens.size < 3) return false
                for (token in faceTokens) {
                    // Valid OBJ corner forms: v, v/vt, v//vn, and v/vt/vn.
                    // Validate the complete token, not just its vertex prefix.
                    if (!token.matches(Regex("-?\\d+(?:/-?\\d+(?:/-?\\d+)?|//-?\\d+)?"))) {
                        return false
                    }
                    val indexText = token.substringBefore('/')
                    val rawIndex = indexText.toIntOrNull() ?: return false
                    if (rawIndex == 0) return false
                    val resolved = if (rawIndex > 0) rawIndex - 1 else vertices.size + rawIndex
                    if (resolved !in vertices.indices) return false
                    indices.add(resolved)
                }
                if (indices.size < 3) return false
                if (indices.size >= 3) {
                    for (i in 1 until indices.size - 1) {
                        if (triangles.size >= 30_000) return false
                        triangles.add(vertices[indices[0]])
                        triangles.add(vertices[indices[i]])
                        triangles.add(vertices[indices[i + 1]])
                    }
                }
            }
        }
        if (triangles.isEmpty()) return false

        var minX = Float.POSITIVE_INFINITY
        var maxX = Float.NEGATIVE_INFINITY
        var minY = Float.POSITIVE_INFINITY
        var maxY = Float.NEGATIVE_INFINITY
        var minZ = Float.POSITIVE_INFINITY
        var maxZ = Float.NEGATIVE_INFINITY
        triangles.forEach { v ->
            minX = minOf(minX, v[0]); maxX = maxOf(maxX, v[0])
            minY = minOf(minY, v[1]); maxY = maxOf(maxY, v[1])
            minZ = minOf(minZ, v[2]); maxZ = maxOf(maxZ, v[2])
        }
        val size = maxOf(maxX - minX, maxY - minY, maxZ - minZ)
        if (!size.isFinite() || size <= 0f) return false
        val targetSize = if (size > 3.0f) 3.2f else 1.15f
        val scale = targetSize / size
        if (!scale.isFinite()) return false
        val centerX = (minX + maxX) * 0.5f
        val centerZ = (minZ + maxZ) * 0.5f
        val out = ArrayList<Float>(triangles.size * 3)
        triangles.forEach { v ->
            out.add((v[0] - centerX) * scale)
            out.add((v[1] - minY) * scale - 0.62f)
            out.add((v[2] - centerZ) * scale)
        }
        // Keep runtime geometry within the same aggregate cap enforced by load().
        // Without this check, a level could save successfully but be rejected on reload.
        val existingMeshFloats = actors.sumOf { it.mesh?.size ?: 0 }
        if (existingMeshFloats + out.size > MAX_TOTAL_MESH_FLOATS) return false
        if (out.size > MAX_ACTOR_MESH_FLOATS) return false
        actors.add(WorldActor(4, -1.8f, -0.2f, out.toFloatArray()))
        return true
    }

    @Synchronized
    fun touch(x: Float, y: Float, down: Boolean) {
        if (down || !dragging) {
            lastX = x
            lastY = y
            dragging = true
            return
        }
        angleY = (angleY + (x - lastX) * 0.6f) % 360f
        angleX = (angleX + (y - lastY) * 0.6f).coerceIn(-78f, 35f)
        lastX = x
        lastY = y
    }

    @Synchronized
    fun endTouch() {
        dragging = false
    }


    @Synchronized
    fun exportState(): String {
        val items = JSONArray()
        actors.forEach { actor ->
            items.put(JSONObject()
                .put("kind", when (actor.kind) { 1 -> "wall"; 2 -> "coin"; 3 -> "enemy"; 4 -> "imported_model"; 36 -> "ramp"; 5 -> "bank_floor"; 6 -> "bank_wall"; 7 -> "bank_wood"; 8 -> "bank_glass"; 9 -> "hostage"; 10 -> "character_head"; 11 -> "security_guard"; 12 -> "vault"; 13 -> "ceiling_lights"; 14 -> "city_road"; 15 -> "sidewalk"; 16 -> "road_marking"; 17 -> "building"; 18 -> "building_windows"; 19 -> "vehicle"; 20 -> "tree_canopy"; 21 -> "tree_trunk"; 22 -> "police_car"; 23 -> "civilian"; 24 -> "traffic_car"; 25 -> "health_pickup"; 26 -> "garage_station"; 31 -> "planted_charge"; 32 -> "michael_torn_mask"; 33 -> "north_yankton_train"; 34 -> "crashed_getaway_car"; 35 -> "crash_smoke"; 37 -> "traffic_signal"; else -> "story_character" })
                .put("x", actor.x.toDouble())
                .put("z", actor.z.toDouble())
                .put("paint", actor.paint)
                .put("style", actor.style)
                .put("vertices", actor.mesh?.size?.div(3) ?: 0))
        }
        return JSONObject()
            .put("app", "unreal-mobile")
            .put("version", 1)
            .put("mode", if (playing) "play" else "edit")
            .put("player", JSONObject().put("x", playerX.toDouble()).put("z", playerZ.toDouble()))
            .put("coins_collected", score)
            .put("mission_stage", missionStage)
            .put("actors", items)
            .toString(2)
    }

    @Synchronized
    fun executeCommands(script: String): String {
        require(script.length <= MAX_AI_COMMAND_CHARS) { "AI Bridge command batch is too large" }
        val root = JSONObject(script)
        require(root.optInt("version", 1) == 1) { "Неизвестная версия команд" }
        val commands = root.getJSONArray("commands")
        require(commands.length() in 1..100) { "Нужно от 1 до 100 команд" }

        // Validate the entire batch before changing the scene. Otherwise a malformed
        // later command could leave earlier additions or mode changes half-applied.
        var plannedPlaying = playing
        for (i in 0 until commands.length()) {
            val command = commands.getJSONObject(i)
            when (val operation = command.getString("op")) {
                "add" -> require(command.optString("type", "wall") in setOf("wall", "coin", "enemy")) {
                    "Тип объекта должен быть wall, coin или enemy"
                }
                "add_wall", "add_coin", "add_enemy", "add_ramp", "toggle_grid",
                "toggle_lighting", "save" -> Unit
                "build_bank", "new_level" -> plannedPlaying = false
                "play_toggle" -> plannedPlaying = !plannedPlaying
                "start_play" -> plannedPlaying = true
                "stop_play" -> plannedPlaying = false
                "move_player" -> {
                    require(plannedPlaying) { "Сначала запусти Play mode" }
                    val dx = command.optDouble("dx", 0.0)
                    val dz = command.optDouble("dz", 0.0)
                    require(dx.isFinite() && dz.isFinite()) {
                        "Координаты движения должны быть конечными числами"
                    }
                }
                else -> throw IllegalArgumentException("Неизвестная команда: $operation")
            }
        }

        var done = 0
        for (i in 0 until commands.length()) {
            val command = commands.getJSONObject(i)
            when (command.getString("op")) {
                "add" -> when (command.optString("type", "wall")) {
                    "wall" -> addActor(1)
                    "coin" -> addActor(2)
                    "enemy" -> addActor(3)
                    else -> throw IllegalArgumentException("Тип объекта должен быть wall, coin или enemy")
                }
                "add_wall" -> addActor(1)
                "add_coin" -> addActor(2)
                "add_enemy" -> addActor(3)
                "add_ramp" -> addActor(36)
                "build_bank" -> buildBankKit()
                "toggle_grid" -> toggleGrid()
                "toggle_lighting" -> toggleLighting()
                "new_level" -> newLevel()
                "play_toggle" -> togglePlay()
                "start_play" -> { if (!playing) togglePlay() }
                "stop_play" -> { if (playing) togglePlay() }
                "move_player" -> {
                    require(playing) { "Сначала запусти Play mode" }
                    movePlayer(command.optDouble("dx", 0.0).toFloat().coerceIn(-1f, 1f),
                        command.optDouble("dz", 0.0).toFloat().coerceIn(-1f, 1f))
                }
                "save" -> Unit
                else -> throw IllegalArgumentException("Неизвестная команда: " + command.optString("op"))
            }
            done++
        }
        return "выполнено команд: $done"
    }

    override fun onSurfaceCreated(gl: GL10?, config: EGLConfig?) {
        GLES20.glClearColor(0.055f, 0.075f, 0.11f, 1f)
        GLES20.glEnable(GLES20.GL_DEPTH_TEST)
        graphicsError = null
        program = 0
        val vertex = "attribute vec3 aPosition; uniform mat4 uMVP; varying mediump vec2 vTexCoord; void main(){ gl_Position=uMVP*vec4(aPosition,1.0); vTexCoord=vec2(aPosition.x+aPosition.y*0.55,aPosition.z+aPosition.y*0.37)*0.74; }"
        val fragment = "precision mediump float; uniform vec4 uColor; uniform sampler2D uCityMaterials; uniform float uTextureEnabled; uniform float uMaterialIndex; varying mediump vec2 vTexCoord; void main(){ if(uTextureEnabled>0.5){ vec2 tileOffset; if(uMaterialIndex<0.5) tileOffset=vec2(0.0,0.0); else if(uMaterialIndex<1.5) tileOffset=vec2(0.5,0.0); else if(uMaterialIndex<2.5) tileOffset=vec2(0.0,0.5); else tileOffset=vec2(0.5,0.5); vec2 uv=tileOffset+vec2(0.01)+fract(vTexCoord)*0.48; vec3 surface=texture2D(uCityMaterials,uv).rgb; gl_FragColor=vec4(mix(uColor.rgb,surface,0.88),uColor.a); } else { gl_FragColor=uColor; } }"

        val vs = try {
            compile(GLES20.GL_VERTEX_SHADER, vertex)
        } catch (error: Exception) {
            graphicsError = "Vertex shader: " + (error.message ?: "compile failed")
            return
        }
        val fs = try {
            compile(GLES20.GL_FRAGMENT_SHADER, fragment)
        } catch (error: Exception) {
            GLES20.glDeleteShader(vs)
            graphicsError = "Fragment shader: " + (error.message ?: "compile failed")
            return
        }

        val linkedProgram = GLES20.glCreateProgram()
        if (linkedProgram == 0) {
            GLES20.glDeleteShader(vs)
            GLES20.glDeleteShader(fs)
            graphicsError = "OpenGL could not create a shader program"
            return
        }
        program = linkedProgram
        GLES20.glAttachShader(program, vs)
        GLES20.glAttachShader(program, fs)
        GLES20.glLinkProgram(program)
        val linkStatus = IntArray(1)
        GLES20.glGetProgramiv(program, GLES20.GL_LINK_STATUS, linkStatus, 0)
        val linkLog = GLES20.glGetProgramInfoLog(program)
        GLES20.glDeleteShader(vs)
        GLES20.glDeleteShader(fs)
        if (linkStatus[0] != GLES20.GL_TRUE) {
            GLES20.glDeleteProgram(program)
            program = 0
            graphicsError = "OpenGL program link failed: " + linkLog.ifBlank { "unknown driver error" }
            return
        }

        positionHandle = GLES20.glGetAttribLocation(program, "aPosition")
        mvpHandle = GLES20.glGetUniformLocation(program, "uMVP")
        colorHandle = GLES20.glGetUniformLocation(program, "uColor")
        cityTextureSamplerHandle = GLES20.glGetUniformLocation(program, "uCityMaterials")
        cityTextureEnabledHandle = GLES20.glGetUniformLocation(program, "uTextureEnabled")
        cityTextureMaterialHandle = GLES20.glGetUniformLocation(program, "uMaterialIndex")
        if (positionHandle < 0 || mvpHandle < 0 || colorHandle < 0 ||
            cityTextureSamplerHandle < 0 || cityTextureEnabledHandle < 0 || cityTextureMaterialHandle < 0) {
            GLES20.glDeleteProgram(program)
            program = 0
            graphicsError = "OpenGL did not expose required shader inputs"
            return
        }
        cube = buffer(cubeVertices())
        sphere = buffer(sphereVertices(12, 18))
        grid = buffer(gridVertices())
        loadCityMaterialTexture()
    }

    private fun loadCityMaterialTexture() {
        cityMaterialTextureId = 0
        cityTextureError = null
        var generatedTexture = 0
        try {
            val pixels = assetManager.open("city_materials.rgb").use { it.readBytes() }
            require(pixels.size == CITY_MATERIAL_TEXTURE_BYTES) {
                "city_materials.rgb must contain exactly $CITY_MATERIAL_TEXTURE_BYTES RGB bytes"
            }
            val texture = IntArray(1)
            GLES20.glGenTextures(1, texture, 0)
            generatedTexture = texture[0]
            check(generatedTexture != 0) { "OpenGL could not allocate the city material texture" }
            GLES20.glBindTexture(GLES20.GL_TEXTURE_2D, generatedTexture)
            GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_MIN_FILTER, GLES20.GL_LINEAR_MIPMAP_LINEAR)
            GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_MAG_FILTER, GLES20.GL_LINEAR)
            GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_WRAP_S, GLES20.GL_CLAMP_TO_EDGE)
            GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_WRAP_T, GLES20.GL_CLAMP_TO_EDGE)
            require(CITY_MATERIAL_TEXTURE_WIDTH > 0 && CITY_MATERIAL_TEXTURE_HEIGHT > 0 &&
                (CITY_MATERIAL_TEXTURE_WIDTH and (CITY_MATERIAL_TEXTURE_WIDTH - 1)) == 0 &&
                (CITY_MATERIAL_TEXTURE_HEIGHT and (CITY_MATERIAL_TEXTURE_HEIGHT - 1)) == 0
            ) { "City material mipmaps require positive power-of-two dimensions" }
            // Discard any unrelated earlier GL error so this upload reports its own failure.
            for (i in 0 until 8) {
                if (GLES20.glGetError() == GLES20.GL_NO_ERROR) break
            }
            GLES20.glPixelStorei(GLES20.GL_UNPACK_ALIGNMENT, 1)
            val pixelBuffer = ByteBuffer.allocateDirect(pixels.size).order(ByteOrder.nativeOrder())
                .put(pixels).apply { position(0) }
            GLES20.glTexImage2D(
                GLES20.GL_TEXTURE_2D, 0, GLES20.GL_RGB,
                CITY_MATERIAL_TEXTURE_WIDTH, CITY_MATERIAL_TEXTURE_HEIGHT, 0,
                GLES20.GL_RGB, GLES20.GL_UNSIGNED_BYTE, pixelBuffer
            )
            val uploadError = GLES20.glGetError()
            check(uploadError == GLES20.GL_NO_ERROR) {
                "OpenGL texture upload failed: 0x" + uploadError.toString(16)
            }
            // Precompute mip levels so distant city surfaces stay sharper with less shimmer.
            GLES20.glGenerateMipmap(GLES20.GL_TEXTURE_2D)
            val mipmapError = GLES20.glGetError()
            check(mipmapError == GLES20.GL_NO_ERROR) {
                "OpenGL mipmap generation failed: 0x" + mipmapError.toString(16)
            }
            cityMaterialTextureId = generatedTexture
            GLES20.glBindTexture(GLES20.GL_TEXTURE_2D, 0)
        } catch (error: Exception) {
            if (generatedTexture != 0) GLES20.glDeleteTextures(1, intArrayOf(generatedTexture), 0)
            cityMaterialTextureId = 0
            cityTextureError = error.message ?: "city material texture could not be loaded"
            android.util.Log.e("BadThefAuto", "City material texture unavailable; using flat materials", error)
        }
    }

    override fun onSurfaceChanged(gl: GL10?, width: Int, height: Int) {
        GLES20.glViewport(0, 0, width, height)
        Matrix.perspectiveM(projection, 0, 48f, width.toFloat() / height.coerceAtLeast(1), 0.1f, 100f)
        Matrix.setLookAtM(view, 0, 0f, 2.1f, 6.2f, 0f, 0f, 0f, 0f, 1f, 0f)
        Matrix.multiplyMM(vp, 0, projection, 0, view, 0)
    }

    override fun onDrawFrame(gl: GL10?) {
        val frameNowNanos = System.nanoTime()
        if (bright) GLES20.glClearColor(0.055f, 0.075f, 0.11f, 1f)
        else GLES20.glClearColor(0.018f, 0.023f, 0.035f, 1f)
        GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT or GLES20.GL_DEPTH_BUFFER_BIT)
        if (program == 0) return
        GLES20.glUseProgram(program)
        updateWorldAi()
        // Copy actor references into a reusable buffer; avoid a new List and Triple each frame.
        synchronized(this) {
            if (renderActorSnapshot.size < actors.size) {
                renderActorSnapshot = arrayOfNulls(maxOf(actors.size, renderActorSnapshot.size * 2))
            }
            for (index in actors.indices) renderActorSnapshot[index] = actors[index]
            for (index in actors.size until renderActorSnapshotCount) renderActorSnapshot[index] = null
            renderActorSnapshotCount = actors.size
            renderSnapshotPlayerX = playerX
            renderSnapshotPlayerZ = playerZ
        }
        val snapshotActors = renderActorSnapshot
        val snapshotCount = renderActorSnapshotCount
        val snapshotPlayerX = renderSnapshotPlayerX
        val snapshotPlayerZ = renderSnapshotPlayerZ
        // Orbit the third-person camera around the player. Touch-drag angles now
        // affect the whole world view (not just the editor grid), with a safe pitch
        // range that keeps the horizon and player visible on small phone screens.
        val cameraYawRadians = Math.toRadians(angleY.toDouble())
        val cameraPitchDegrees = (18f + (angleX + 25f) * 0.7f).coerceIn(6f, 55f)
        val cameraPitchRadians = Math.toRadians(cameraPitchDegrees.toDouble())
        val cameraDistance = 5.15f
        val cameraHorizontal = cameraDistance * cos(cameraPitchRadians).toFloat()
        val cameraX = snapshotPlayerX + sin(cameraYawRadians).toFloat() * cameraHorizontal
        val cameraY = 0.35f + cameraDistance * sin(cameraPitchRadians).toFloat()
        val cameraZ = snapshotPlayerZ + cos(cameraYawRadians).toFloat() * cameraHorizontal
        Matrix.setLookAtM(view, 0, cameraX, cameraY, cameraZ,
            snapshotPlayerX, 0.35f, snapshotPlayerZ, 0f, 1f, 0f)
        Matrix.multiplyMM(vp, 0, projection, 0, view, 0)
        Matrix.setIdentityM(model, 0)
        if (showGrid) draw(grid, GLES20.GL_LINES, grid.capacity() / 3, renderGridColor, combine(model))
        for (actorIndex in 0 until snapshotCount) {
            val actor = snapshotActors[actorIndex] ?: continue
            if (driving && actor.kind == 19 && distance(actor.x, actor.z, snapshotPlayerX, snapshotPlayerZ) < 0.15f) {
                continue
            }
            Matrix.setIdentityM(itemMatrix, 0)
            when (actor.kind) {
                1 -> {
                    Matrix.translateM(itemMatrix, 0, actor.x, -0.30f, actor.z)
                    Matrix.scaleM(itemMatrix, 0, 0.72f, 0.72f, 0.72f)
                    draw(cube, GLES20.GL_TRIANGLES, 36, actorMarkerBlueColor, combine(itemMatrix))
                }
                2 -> {
                    Matrix.translateM(itemMatrix, 0, actor.x, -0.40f, actor.z)
                    Matrix.rotateM(itemMatrix, 0, (System.nanoTime() / 12_000_000L % 360).toFloat(), 0f, 1f, 0f)
                    Matrix.scaleM(itemMatrix, 0, 0.25f, 0.25f, 0.25f)
                    draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3, collectibleGoldColor, combine(itemMatrix))
                }
                3 -> {
                    val phase = (frameNowNanos / 210_000_000.0 + actor.x * 2.0).toFloat()
                    if (!prologueComplete && prologueStage == 8) {
                        drawHumanoid(actor.x, actor.z, 11, phase, false)
                        drawCharacterPart(actor.x, actor.z, 0f, 0.49f, 0f,
                            0.25f, 0.065f, 0.24f, prologueGuardAccessoryColor)
                        drawCharacterPart(actor.x, actor.z, 0f, 0.45f, 0.16f,
                            0.28f, 0.025f, 0.12f, prologueGuardAccessoryColor)
                    } else {
                        drawHumanoid(actor.x, actor.z, actor.style.coerceIn(0, 5), phase, false)
                    }
                }
                23 -> {
                    val phase = (frameNowNanos / 190_000_000.0 + actor.x * 1.6 + actor.z).toFloat()
                    drawHumanoid(actor.x, actor.z, actor.style.coerceIn(0, 4), phase, true)
                }
                27 -> {
                    val showBrad = actor.style != 9 || !prologueComplete || missionStage >= 3
                    if (showBrad) {
                        val phase = (frameNowNanos / 260_000_000.0 + actor.x * 1.3 + actor.z).toFloat()
                        val guard = if (!prologueComplete && prologueStage == 4) {
                            run {
                                var found: WorldActor? = null
                                for (guardIndex in 0 until snapshotCount) {
                                    val candidate = snapshotActors[guardIndex] ?: continue
                                    if (candidate.kind == 3) { found = candidate; break }
                                }
                                found
                            }
                        } else null
                        val isGrabbedMichael = !prologueComplete && prologueStage == 4 &&
                            actor.style == 6 && guard != null &&
                            distance(actor.x, actor.z, guard.x, guard.z) < 0.95f
                        if (isGrabbedMichael) {
                            drawDownedCharacter(actor.x, actor.z, actor.style)
                        } else {
                            drawHumanoid(actor.x, actor.z, actor.style.coerceIn(0, 10), phase, false)
                        }
                    }
                }
                29 -> drawDownedCharacter(actor.x, actor.z, actor.style)
                37 -> {
                    val verticalGreen = (frameNowNanos / 14_000_000_000L) % 2L == 0L
                    val signalGreen = if (actor.style == 0) verticalGreen else !verticalGreen
                    Matrix.setIdentityM(itemMatrix, 0)
                    Matrix.translateM(itemMatrix, 0, actor.x + 0.36f, 0.77f, actor.z + 0.02f)
                    Matrix.scaleM(itemMatrix, 0, 0.15f, 0.36f, 0.11f)
                    draw(cube, GLES20.GL_TRIANGLES, 36, trafficLightHousingColor, combine(itemMatrix))
                    for (bulb in 0..2) {
                        val active = if (signalGreen) bulb == 2 else bulb == 0
                        val color = if (active) trafficLightBulbColors[bulb]
                            else trafficLightDimBulbColors[bulb]
                        Matrix.setIdentityM(itemMatrix, 0)
                        Matrix.translateM(itemMatrix, 0, actor.x + 0.36f, 0.96f - bulb * 0.19f, actor.z + 0.145f)
                        Matrix.scaleM(itemMatrix, 0, 0.065f, 0.065f, 0.045f)
                        draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3, color, combine(itemMatrix))
                    }
                }
                in 4..36 -> {
                    Matrix.translateM(itemMatrix, 0, actor.x, 0f, actor.z)
                    if (actor.kind == 24) {
                        val heading = when (actor.style.coerceIn(0, 3)) {
                            1 -> 180f
                            2 -> 90f
                            3 -> -90f
                            else -> 0f
                        }
                        Matrix.rotateM(itemMatrix, 0, heading, 0f, 1f, 0f)
                    }
                    val meshBuffer = cachedMeshBuffer(actor.mesh)
                    val tint = when (actor.kind) {
                        5 -> if (cityWorld && !prologueComplete) actorSnowTint else actorBuildingTint
                        19, 34 -> carPaintColor(actor.paint)
                        else -> actorTintColors.getOrNull(actor.kind) ?: actorDefaultTint
                    }
                    // The North Yankton prologue stays snowy and untextured; district
                    // materials are enabled only after Los Santos becomes the active chapter.
                    val materialIndex = if (cityWorld && prologueComplete) when (actor.kind) {
                        17 -> 0 // brick and weathered facade
                        18 -> 1 // reflective blue glass
                        14 -> 3 // asphalt road surface
                        15, 26 -> 2 // concrete sidewalks and architectural trim
                        else -> -1
                    } else -1
                    draw(meshBuffer, GLES20.GL_TRIANGLES, meshBuffer.capacity() / 3, tint, combine(itemMatrix), materialIndex)
                    // A pulsing beacon marks the active garage objective.
                    val activeStoryBeacon = false
                    if (actor.kind == 26 && activeStoryBeacon) {
                        val pulse = (sin(frameNowNanos / 260_000_000.0).toFloat() + 1f) * 0.5f
                        Matrix.setIdentityM(itemMatrix, 0)
                        Matrix.translateM(itemMatrix, 0, actor.x, 0.86f, actor.z)
                        Matrix.scaleM(itemMatrix, 0, 0.075f, 0.82f, 0.075f)
                        draw(cube, GLES20.GL_TRIANGLES, 36,
                            missionBeaconStemColor, combine(itemMatrix))
                        Matrix.setIdentityM(itemMatrix, 0)
                        Matrix.translateM(itemMatrix, 0, actor.x, 1.62f + pulse * 0.20f, actor.z)
                        Matrix.scaleM(itemMatrix, 0, 0.27f + pulse * 0.05f, 0.27f + pulse * 0.05f,
                            0.27f + pulse * 0.05f)
                        draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3,
                            missionBeaconGlowColor, combine(itemMatrix))
                        Matrix.setIdentityM(itemMatrix, 0)
                        Matrix.translateM(itemMatrix, 0, actor.x, 0.48f, actor.z)
                        Matrix.scaleM(itemMatrix, 0, 0.58f, 0.045f, 0.58f)
                        draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3,
                            missionBeaconBaseColor, combine(itemMatrix))
                    }
                    if (actor.kind == 19 || actor.kind == 22 || actor.kind == 24) {
                        // Vehicle details use the same local heading as the body mesh.
                        // Reusing the shared item matrix avoids per-frame matrix allocation.
                        val heading = if (actor.kind == 24) when (actor.style.coerceIn(0, 3)) {
                            1 -> 180f
                            2 -> 90f
                            3 -> -90f
                            else -> 0f
                        } else 0f
                        if (actor.style == 11) {
                            drawVehicleDetail(actor, heading, 0f, -0.38f, -0.62f, 0.13f, 0.13f, 0.13f, vehicleRubberColor, true)
                            drawVehicleDetail(actor, heading, 0f, -0.38f, 0.62f, 0.13f, 0.13f, 0.13f, vehicleRubberColor, true)
                        } else {
                            for (wheelIndex in 0 until 4) {
                                val wheelX = if (wheelIndex < 2) -0.37f else 0.37f
                                val wheelZ = if (wheelIndex % 2 == 0) -0.76f else 0.76f
                                drawVehicleDetail(actor, heading, wheelX, -0.36f, wheelZ,
                                    0.14f, 0.14f, 0.11f, vehicleRubberColor, true)
                            }
                        }
                        // Front lamps and a broad windshield turn with horizontal traffic.
                        for (lampIndex in 0 until 2) {
                            val lampX = if (lampIndex == 0) -0.25f else 0.25f
                            drawVehicleDetail(actor, heading, lampX, -0.20f, 1.245f,
                                0.085f, 0.065f, 0.035f, vehicleLampColor, true)
                        }
                        drawVehicleDetail(actor, heading, 0f, 0.03f, 0.205f,
                            0.32f, 0.15f, 0.025f, vehicleGlassColor, false)
                        // Rear lamps and side mirrors improve vehicle readability from every camera angle.
                        for (lampIndex in 0 until 2) {
                            val lampX = if (lampIndex == 0) -0.25f else 0.25f
                            drawVehicleDetail(actor, heading, lampX, -0.20f, -1.245f,
                                0.075f, 0.06f, 0.035f, vehicleTailLampColor, true)
                            drawVehicleDetail(actor, heading, lampX * 1.65f, 0.02f, 0.12f,
                                0.045f, 0.035f, 0.12f, vehicleGlassColor, false)
                        }
                    }
                    if (actor.kind == 22) {
                        // Alternating red/blue roof beacons make active pursuit readable.
                        val redPhase = (frameNowNanos / 220_000_000L) % 2L == 0L
                        for (beaconIndex in 0 until 2) {
                            val active = if (beaconIndex == 0) redPhase else !redPhase
                            if (active) {
                                val beaconX = if (beaconIndex == 0) -0.22f else 0.22f
                                val beaconColor = if (beaconIndex == 0) policeRedBeaconColor else policeBlueBeaconColor
                                Matrix.setIdentityM(itemMatrix, 0)
                                Matrix.translateM(itemMatrix, 0, actor.x + beaconX, 0.25f, actor.z - 0.12f)
                                Matrix.scaleM(itemMatrix, 0, 0.105f, 0.055f, 0.09f)
                                draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3, beaconColor, combine(itemMatrix))
                            }
                        }
                    }
                }
            }
        }

        // Mission navigation: point to the active story target without adding blockers.
        // Reuse the actor snapshot and primitive selectors; this adds no per-frame collections.
        var objectiveX = Float.NaN
        var objectiveZ = Float.NaN
        var objectiveKind = -1
        var objectiveStyle = -1
        when (missionStage) {
            0, 3, 5 -> {
                objectiveKind = 27 // Lamar
                objectiveStyle = 10
            }
            1 -> objectiveKind = 19 // A nearby car for the first drive
            4 -> {
                objectiveKind = 19
                objectiveStyle = 11
            }
            6, 7, 9 -> {
                objectiveKind = 27 // Simeon at the dealership
                objectiveStyle = 12
            }
            8 -> {
                objectiveKind = 19 // The marked De Santa SUV
                objectiveStyle = 12
            }
            13 -> {
                objectiveKind = 4
                objectiveStyle = 9
            }
            14 -> {
                objectiveX = 0.0f
                objectiveZ = 22.8f
            }
        }
        // North Yankton prologue objectives override the Los Santos mission marker.
        // Each stage points at its actual story actor, pickup, vehicle, or escape area.
        if (!prologueComplete) {
            when (prologueStage) {
                0 -> { objectiveKind = 27; objectiveStyle = 9 }
                1 -> { objectiveKind = 27; objectiveStyle = 7 }
                3 -> { objectiveKind = 2 }
                4 -> { objectiveKind = 27; objectiveStyle = 6 }
                5, 15 -> { objectiveKind = 19 }
                6 -> {
                    objectiveX = playerX + lastPlayerDirectionX * 10f
                    objectiveZ = playerZ + lastPlayerDirectionZ * 10f
                }
                7 -> { objectiveKind = 33 }
                8 -> { objectiveKind = 27; objectiveStyle = 9 }
                9 -> { objectiveKind = 29; objectiveStyle = 9 }
                10 -> { objectiveKind = 27; objectiveStyle = 4 }
                11 -> { objectiveX = -13.0f; objectiveZ = -15.0f }
                12 -> { objectiveKind = 27; objectiveStyle = 6 }
                13 -> { objectiveKind = 27; objectiveStyle = 9 }
                14 -> { objectiveX = 0.0f; objectiveZ = 7.8f }
            }
        }
        // During the first Los Santos pursuit, guide the player away from the
        // closest patrol instead of pointing at a police car. The escape timer
        // requires breaking line-of-sight, so a moving waypoint is more useful.
        if (missionStage == 2) {
            var nearestPoliceDistance = Float.MAX_VALUE
            var nearestPoliceX = Float.NaN
            var nearestPoliceZ = Float.NaN
            for (index in 0 until snapshotCount) {
                val police = snapshotActors[index] ?: continue
                if (police.kind != 22) continue
                val dx = playerX - police.x
                val dz = playerZ - police.z
                val distanceSquared = dx * dx + dz * dz
                if (distanceSquared < nearestPoliceDistance) {
                    nearestPoliceDistance = distanceSquared
                    nearestPoliceX = police.x
                    nearestPoliceZ = police.z
                }
            }
            if (nearestPoliceX.isFinite() && nearestPoliceZ.isFinite()) {
                val awayX = playerX - nearestPoliceX
                val awayZ = playerZ - nearestPoliceZ
                val awayLength = sqrt(awayX * awayX + awayZ * awayZ).coerceAtLeast(0.001f)
                objectiveX = playerX + awayX / awayLength * 12f
                objectiveZ = playerZ + awayZ / awayLength * 12f
            }
        }
        if (objectiveKind >= 0) {
            var nearestDistance = Float.MAX_VALUE
            for (index in 0 until snapshotCount) {
                val objective = snapshotActors[index] ?: continue
                if (objective.kind != objectiveKind ||
                    (objectiveStyle >= 0 && objective.style != objectiveStyle)) continue
                val dx = objective.x - playerX
                val dz = objective.z - playerZ
                val distanceSquared = dx * dx + dz * dz
                if (distanceSquared < nearestDistance) {
                    nearestDistance = distanceSquared
                    objectiveX = objective.x
                    objectiveZ = objective.z
                }
            }
        }
        if (objectiveX.isFinite() && objectiveZ.isFinite()) {
            val pulse = (sin(frameNowNanos / 250_000_000.0).toFloat() + 1f) * 0.5f
            Matrix.setIdentityM(itemMatrix, 0)
            Matrix.translateM(itemMatrix, 0, objectiveX, 0.86f, objectiveZ)
            Matrix.scaleM(itemMatrix, 0, 0.075f, 0.82f, 0.075f)
            draw(cube, GLES20.GL_TRIANGLES, 36, missionBeaconStemColor, combine(itemMatrix))
            Matrix.setIdentityM(itemMatrix, 0)
            Matrix.translateM(itemMatrix, 0, objectiveX, 1.62f + pulse * 0.20f, objectiveZ)
            Matrix.scaleM(itemMatrix, 0, 0.27f + pulse * 0.05f, 0.27f + pulse * 0.05f,
                0.27f + pulse * 0.05f)
            draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3,
                missionBeaconGlowColor, combine(itemMatrix))
            Matrix.setIdentityM(itemMatrix, 0)
            Matrix.translateM(itemMatrix, 0, objectiveX, 0.48f, objectiveZ)
            Matrix.scaleM(itemMatrix, 0, 0.58f, 0.045f, 0.58f)
            draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3,
                missionBeaconBaseColor, combine(itemMatrix))
        }

        // Short-lived tracer connects the player to the actual hit point.
        if (frameNowNanos - lastShotNanos in 0L..150_000_000L) {
            val tracerAge = (frameNowNanos - lastShotNanos).toFloat() / 150_000_000f
            val dx = lastShotX - lastShotStartX
            val dz = lastShotZ - lastShotStartZ
            val length = sqrt(dx * dx + dz * dz).coerceAtLeast(0.1f)
            Matrix.setIdentityM(itemMatrix, 0)
            Matrix.translateM(itemMatrix, 0,
                (lastShotStartX + lastShotX) * 0.5f, 0.22f, (lastShotStartZ + lastShotZ) * 0.5f)
            Matrix.rotateM(itemMatrix, 0, Math.toDegrees(kotlin.math.atan2(dx, dz).toDouble()).toFloat(), 0f, 1f, 0f)
            Matrix.scaleM(itemMatrix, 0, 0.025f * (1f - tracerAge * 0.45f), 0.025f, length * 0.5f)
            draw(cube, GLES20.GL_TRIANGLES, 36,
                tracerColor, combine(itemMatrix))
        }

        // Compact muzzle flash at the player's firing position, synchronized with the tracer.
        if (frameNowNanos - lastShotNanos in 0L..95_000_000L) {
            val flashAge = (frameNowNanos - lastShotNanos).toFloat() / 95_000_000f
            val flashSize = 0.075f + (1f - flashAge) * 0.075f
            Matrix.setIdentityM(itemMatrix, 0)
            Matrix.translateM(itemMatrix, 0, lastShotStartX, 0.43f, lastShotStartZ)
            Matrix.scaleM(itemMatrix, 0, flashSize, flashSize * 0.72f, flashSize)
            draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3,
                muzzleFlashColor, combine(itemMatrix))
        }

        // Brief impact spark makes successful mobile weapon shots readable.
        if (frameNowNanos - lastShotNanos in 0L..260_000_000L) {
            val age = (frameNowNanos - lastShotNanos).toFloat() / 260_000_000f
            val pulse = 0.10f + (1f - age) * 0.13f
            Matrix.setIdentityM(itemMatrix, 0)
            Matrix.translateM(itemMatrix, 0, lastShotX, 0.16f, lastShotZ)
            Matrix.scaleM(itemMatrix, 0, pulse, pulse, pulse)
            draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3,
                impactFlashColor, combine(itemMatrix))
        }

        if (driving) {
            Matrix.setIdentityM(itemMatrix, 0)
            Matrix.translateM(itemMatrix, 0, snapshotPlayerX, -0.34f, snapshotPlayerZ)
            Matrix.scaleM(itemMatrix, 0, 0.92f, 0.34f, 1.45f)
            draw(cube, GLES20.GL_TRIANGLES, 36, carPaintColor(drivingVehicle?.paint ?: 0), combine(itemMatrix))
            Matrix.setIdentityM(itemMatrix, 0)
            Matrix.translateM(itemMatrix, 0, snapshotPlayerX, -0.02f, snapshotPlayerZ - 0.12f)
            Matrix.scaleM(itemMatrix, 0, 0.48f, 0.34f, 0.62f)
            draw(cube, GLES20.GL_TRIANGLES, 36, playerVehicleGlassColor, combine(itemMatrix))
            for (wheelIndex in 0 until 4) {
                val wheelX = if (wheelIndex < 2) -0.76f else 0.76f
                val wheelZ = if (wheelIndex % 2 == 0) -0.92f else 0.92f
                Matrix.setIdentityM(itemMatrix, 0)
                Matrix.translateM(itemMatrix, 0, snapshotPlayerX + wheelX, -0.48f, snapshotPlayerZ + wheelZ)
                Matrix.scaleM(itemMatrix, 0, 0.22f, 0.22f, 0.22f)
                draw(sphere, GLES20.GL_TRIANGLES, sphere.capacity() / 3, playerVehicleTireColor, combine(itemMatrix))
            }
        } else {
            val playerMoving = playing && frameNowNanos - lastPlayerMoveNanos < 520_000_000L
            val playerPhase = (frameNowNanos / (if (sprinting) 78_000_000L else 118_000_000L)).toFloat()
            drawHumanoid(snapshotPlayerX, snapshotPlayerZ, selectedHeroStyle(), playerPhase, playerMoving, true, covering)
        }
    }

    // A renderer method avoids allocating a captured local function for every car each frame.
    private fun drawVehicleDetail(
        actor: WorldActor, heading: Float,
        px: Float, py: Float, pz: Float,
        sx: Float, sy: Float, sz: Float,
        color: FloatArray, round: Boolean
    ) {
        Matrix.setIdentityM(itemMatrix, 0)
        Matrix.translateM(itemMatrix, 0, actor.x, 0f, actor.z)
        if (heading != 0f) Matrix.rotateM(itemMatrix, 0, heading, 0f, 1f, 0f)
        Matrix.translateM(itemMatrix, 0, px, py, pz)
        Matrix.scaleM(itemMatrix, 0, sx, sy, sz)
        val mesh = if (round) sphere else cube
        val count = if (round) sphere.capacity() / 3 else 36
        draw(mesh, GLES20.GL_TRIANGLES, count, color, combine(itemMatrix))
    }

    private fun drawHumanoid(x: Float, z: Float, outfit: Int, phase: Float, moving: Boolean, player: Boolean = false, crouching: Boolean = false) {
        val stanceDrop = if (crouching) -0.20f else 0f
        val walkAmplitude = if (sprinting && player) 34f else 23f
        val walk = if (moving) sin(phase) * walkAmplitude else sin(phase * 0.35f) * 2.2f
        // Subtle idle breathing and weight shift keep stationary NPCs from looking frozen.
        val idleBreath = if (moving) 0f else sin(phase * 0.7f) * 0.012f
        val idleSway = if (moving) 0f else sin(phase * 0.55f) * 2.8f
        val paletteIndex = outfit.coerceIn(0, 11)
        val shirt = characterShirts[paletteIndex]
        val pants = characterPants[paletteIndex % characterPants.size]
        val hairIndex = when (paletteIndex) { 7 -> 2; 8, 10 -> 3; 9 -> 1; else -> 0 }
        val hair = characterHair[hairIndex]
        val skin = characterSkins[paletteIndex]
        val sweptHair = paletteIndex == 1 || paletteIndex == 3 || paletteIndex == 5 || paletteIndex == 6 || paletteIndex == 9
        val shoeColor = humanoidShoeColor
        val beltColor = humanoidBeltColor
        val jointColor = skin
        // Torso, neck and head.
        drawCharacterPart(x, z, 0f, -0.14f + stanceDrop, 0f, 0.34f, 0.46f + idleBreath, 0.23f, shirt)
        drawCharacterPart(x, z, 0f, 0.12f + stanceDrop, 0.015f, 0.105f, 0.10f, 0.105f, skin, round = true)
        drawCharacterPart(x, z, 0f, 0.30f + stanceDrop, 0f, 0.22f, 0.24f, 0.22f, skin, round = true)
        drawCharacterPart(x, z, if (sweptHair) -0.035f else 0f, 0.47f + stanceDrop, -0.015f,
            if (sweptHair) 0.25f else 0.23f, if (sweptHair) 0.085f else 0.10f, 0.23f, hair, idleSway * 0.18f)
        drawCharacterPart(x, z, -0.075f, 0.325f + stanceDrop, 0.194f, 0.027f, 0.027f, 0.018f, characterEyes)
        drawCharacterPart(x, z, 0.075f, 0.325f + stanceDrop, 0.194f, 0.027f, 0.027f, 0.018f, characterEyes)
        drawCharacterPart(x, z, 0f, 0.245f + stanceDrop, 0.205f, 0.055f, 0.018f, 0.014f, characterMouth)
        // Waist details give the torso a clearer silhouette.
        drawCharacterPart(x, z, 0f, -0.385f + stanceDrop, 0.012f, 0.30f, 0.055f, 0.245f, beltColor)
        drawCharacterPart(x, z, 0f, -0.385f + stanceDrop, 0.145f, 0.065f, 0.045f, 0.025f,
            humanoidBeltBuckleColor)
        // Upper arms, elbows, forearms and hands are separate articulated-looking pieces.
        for (sideIndex in 0 until 2) {
            val side = if (sideIndex == 0) -1f else 1f
            val armSwing = if (side < 0f) walk * 0.72f else -walk * 0.72f
            drawCharacterPart(x, z, side * 0.245f, -0.105f + stanceDrop, 0.005f,
                0.115f, 0.245f, 0.135f, shirt, armSwing + idleSway * side * 0.45f)
            drawCharacterPart(x, z, side * 0.275f, -0.265f + stanceDrop, 0.055f,
                0.075f, 0.075f, 0.075f, jointColor, round = true)
            drawCharacterPart(x, z, side * 0.285f, -0.335f + stanceDrop, 0.105f,
                0.075f, 0.17f, 0.075f, skin, armSwing * 0.55f)
            drawCharacterPart(x, z, side * 0.29f, -0.425f + stanceDrop, 0.15f,
                0.075f, 0.085f, 0.075f, skin, round = true)
        }
        // Legs have visible knees and shoes, rather than two plain blocks.
        for (sideIndex in 0 until 2) {
            val side = if (sideIndex == 0) -1f else 1f
            val legSwing = if (side < 0f) -walk * 0.85f else walk * 0.85f
            drawCharacterPart(x, z, side * 0.12f, -0.48f + stanceDrop, 0f,
                0.14f, 0.25f, 0.15f, pants, legSwing)
            drawCharacterPart(x, z, side * 0.12f, -0.615f + stanceDrop, 0.015f,
                0.115f, 0.075f, 0.12f, pants, legSwing, round = true)
            drawCharacterPart(x, z, side * 0.12f, -0.705f + stanceDrop, 0.075f,
                0.145f, 0.075f, 0.23f, shoeColor, legSwing)
        }

        // A compact sidearm stays attached to the player's right hand.
        // A short recoil kick is driven by the same timestamp as the muzzle flash.
        if (player && !driving) {
            val shotAge = (System.nanoTime() - lastShotNanos).coerceAtLeast(0L)
            val recoil = if (shotAge < 105_000_000L) -16f * (1f - shotAge / 105_000_000f) else 0f
            val weaponColor = playerWeaponColor
            drawCharacterPart(x, z, 0.34f, -0.19f + stanceDrop, 0.18f,
                0.075f, 0.055f, 0.12f, weaponColor, recoil)
            drawCharacterPart(x, z, 0.35f, -0.16f + stanceDrop, 0.29f,
                0.035f, 0.035f, 0.12f, weaponColor, recoil)
            drawCharacterPart(x, z, 0.34f, -0.27f + stanceDrop, 0.19f,
                0.045f, 0.075f, 0.045f, weaponColor, recoil)
        }
    }

    private fun drawDownedCharacter(x: Float, z: Float, style: Int) {
        val outfit = if (style == 9) 9 else 6
        val shirt = characterShirts[outfit]
        val pants = characterPants[outfit % characterPants.size]
        val skin = characterSkins[outfit]
        val hair = characterHair[if (outfit == 9) 1 else 0]
        // A low horizontal silhouette shows that the character has fallen.
        drawCharacterPart(x, z, 0f, -0.52f, 0f, 0.30f, 0.12f, 0.52f, shirt)
        drawCharacterPart(x, z, 0f, -0.48f, 0.54f, 0.17f, 0.13f, 0.17f, skin, round = true)
        drawCharacterPart(x, z, 0f, -0.39f, 0.54f, 0.18f, 0.045f, 0.17f, hair)
        drawCharacterPart(x, z, -0.13f, -0.53f, -0.54f, 0.12f, 0.10f, 0.34f, pants)
        drawCharacterPart(x, z, 0.13f, -0.53f, -0.54f, 0.12f, 0.10f, 0.34f, pants)
        drawCharacterPart(x, z, -0.39f, -0.51f, 0.02f, 0.30f, 0.09f, 0.12f, shirt)
        drawCharacterPart(x, z, 0.39f, -0.51f, 0.02f, 0.30f, 0.09f, 0.12f, shirt)
    }

    private fun drawCharacterPart(
        x: Float, z: Float, px: Float, py: Float, pz: Float,
        sx: Float, sy: Float, sz: Float, color: FloatArray,
        swing: Float = 0f, round: Boolean = false
    ) {
        Matrix.setIdentityM(itemMatrix, 0)
        Matrix.translateM(itemMatrix, 0, x + px, py, z + pz)
        if (swing != 0f) Matrix.rotateM(itemMatrix, 0, swing, 1f, 0f, 0f)
        Matrix.scaleM(itemMatrix, 0, sx, sy, sz)
        val mesh = if (round) sphere else cube
        val count = if (round) sphere.capacity() / 3 else 36
        draw(mesh, GLES20.GL_TRIANGLES, count, color, combine(itemMatrix))
    }

    private fun carPaintColor(paint: Int): FloatArray = carPaintColors[paint.coerceIn(0, 4)]

    private fun combine(local: FloatArray): FloatArray {
        Matrix.multiplyMM(combinedMatrix, 0, model, 0, local, 0)
        return combinedMatrix
    }

    private fun draw(
        mesh: FloatBuffer, mode: Int, count: Int, color: FloatArray,
        transform: FloatArray, materialIndex: Int = -1
    ) {
        Matrix.multiplyMM(mvp, 0, vp, 0, transform, 0)
        GLES20.glUniformMatrix4fv(mvpHandle, 1, false, mvp, 0)
        val litColor = if (bright) color else shadedColor.apply {
            this[0] = color[0] * 0.48f
            this[1] = color[1] * 0.54f
            this[2] = color[2] * 0.72f
            this[3] = color[3]
        }
        GLES20.glUniform4fv(colorHandle, 1, litColor, 0)
        val useTexture = materialIndex in 0..3 && cityMaterialTextureId != 0
        GLES20.glUniform1f(cityTextureEnabledHandle, if (useTexture) 1f else 0f)
        if (useTexture) {
            GLES20.glActiveTexture(GLES20.GL_TEXTURE0)
            GLES20.glBindTexture(GLES20.GL_TEXTURE_2D, cityMaterialTextureId)
            GLES20.glUniform1i(cityTextureSamplerHandle, 0)
            GLES20.glUniform1f(cityTextureMaterialHandle, materialIndex.toFloat())
        }
        mesh.position(0)
        GLES20.glEnableVertexAttribArray(positionHandle)
        GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, mesh)
        GLES20.glDrawArrays(mode, 0, count)
        GLES20.glDisableVertexAttribArray(positionHandle)
    }

    private fun compile(type: Int, source: String): Int {
        val shader = GLES20.glCreateShader(type)
        GLES20.glShaderSource(shader, source)
        GLES20.glCompileShader(shader)
        val status = IntArray(1)
        GLES20.glGetShaderiv(shader, GLES20.GL_COMPILE_STATUS, status, 0)
        if (status[0] != GLES20.GL_TRUE) {
            val info = GLES20.glGetShaderInfoLog(shader).ifBlank { "unknown shader compiler error" }
            GLES20.glDeleteShader(shader)
            throw IllegalStateException(info)
        }
        return shader
    }

    private fun buffer(values: FloatArray): FloatBuffer =
        ByteBuffer.allocateDirect(values.size * 4).order(ByteOrder.nativeOrder()).asFloatBuffer().put(values).also { it.position(0) }

    private fun cachedMeshBuffer(values: FloatArray?): FloatBuffer {
        if (values == null || values.isEmpty()) return cube
        synchronized(meshBuffers) {
            return meshBuffers[values] ?: buffer(values).also { meshBuffers[values] = it }
        }
    }

    private fun cubeVertices(): FloatArray {
        val p = arrayOf(
            floatArrayOf(-0.45f, -0.45f, 0.45f), floatArrayOf(0.45f, -0.45f, 0.45f),
            floatArrayOf(0.45f, 0.45f, 0.45f), floatArrayOf(-0.45f, 0.45f, 0.45f),
            floatArrayOf(0.45f, -0.45f, -0.45f), floatArrayOf(-0.45f, -0.45f, -0.45f),
            floatArrayOf(-0.45f, 0.45f, -0.45f), floatArrayOf(0.45f, 0.45f, -0.45f)
        )
        val faces = arrayOf(
            intArrayOf(0, 1, 2, 3), intArrayOf(4, 5, 6, 7), intArrayOf(5, 0, 3, 6),
            intArrayOf(1, 4, 7, 2), intArrayOf(3, 2, 7, 6), intArrayOf(5, 4, 1, 0)
        )
        val out = ArrayList<Float>()
        for (face in faces) for (i in intArrayOf(0, 1, 2, 0, 2, 3)) {
            for (n in p[face[i]]) out.add(n)
        }
        return out.toFloatArray()
    }

    private fun sphereVertices(stacks: Int, slices: Int): FloatArray {
        val out = ArrayList<Float>()
        fun point(i: Int, j: Int): FloatArray {
            val a = Math.PI * i / stacks
            val b = 2.0 * Math.PI * j / slices
            return floatArrayOf((sin(a) * cos(b)).toFloat() * 0.9f, cos(a).toFloat() * 0.9f, (sin(a) * sin(b)).toFloat() * 0.9f)
        }
        for (i in 0 until stacks) for (j in 0 until slices) {
            val a = point(i, j)
            val b = point(i + 1, j)
            val c = point(i + 1, j + 1)
            val d = point(i, j + 1)
            for (v in arrayOf(a, b, c, a, c, d)) for (n in v) out.add(n)
        }
        return out.toFloatArray()
    }

    private fun gridVertices(): FloatArray {
        val out = ArrayList<Float>()
        for (i in -5..5) {
            val n = i * 0.55f
            out.addAll(listOf(n, -0.62f, -2.75f, n, -0.62f, 2.75f))
            out.addAll(listOf(-2.75f, -0.62f, n, 2.75f, -0.62f, n))
        }
        return out.toFloatArray()
    }
}
