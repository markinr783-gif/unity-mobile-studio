package com.markin.pcgamestudio

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.content.Intent
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Path
import android.graphics.PointF
import android.graphics.Typeface
import android.os.Bundle
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.util.Locale
import kotlin.math.cos
import kotlin.math.sin

private data class SceneObject(
    val id: String,
    var name: String,
    val type: String,
    var x: Float = 0f,
    var y: Float = 0f,
    var z: Float = 0f,
    var scale: Float = 1f,
    var rotation: Float = 0f,
    var material: Int = 0
)

private data class StudioProject(
    var name: String = "Starter Game",
    var script: String = DEFAULT_SCRIPT,
    val objects: MutableList<SceneObject> = mutableListOf()
) {
    companion object {
        const val DEFAULT_SCRIPT = """// PC Game Studio · starter script
// This first version stores editable JavaScript source.
// Runtime scripting will be added in a later milestone.

const game = {
  title: "My First Game",
  player: { x: 0, y: 0, speed: 4 },
  start() {
    console.log("Game started!");
  }
};

game.start();
"""
    }
}

class MainActivity : Activity() {
    private lateinit var root: LinearLayout
    private lateinit var content: LinearLayout
    private lateinit var headerTitle: TextView
    private var project = StudioProject().apply {
        objects.add(SceneObject("camera-1", "Main Camera", "Camera", 0f, 1f, 5f))
        objects.add(SceneObject("light-1", "Directional Light", "Light", 0f, 3f, 0f))
        objects.add(SceneObject("cube-1", "Cube", "Cube"))
    }
    private var selectedIndex = 2
    private val accent = Color.rgb(87, 164, 255)
    private val surface = Color.rgb(26, 34, 48)
    private val panel = Color.rgb(34, 45, 62)
    private val textMain = Color.rgb(237, 243, 250)
    private val textMuted = Color.rgb(155, 172, 194)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = Color.rgb(13, 19, 29)
        window.navigationBarColor = Color.rgb(13, 19, 29)
        loadLastProject()
        buildShell()
        showHome()
    }

    private fun dp(value: Int): Int = (value * resources.displayMetrics.density).toInt()

    private fun buildShell() {
        root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(surface)
        }
        val header = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(18), 0, dp(18), 0)
            setBackgroundColor(Color.rgb(13, 19, 29))
        }
        headerTitle = TextView(this).apply {
            text = "PC GAME STUDIO"
            textSize = 17f
            typeface = Typeface.DEFAULT_BOLD
            setTextColor(textMain)
        }
        header.addView(headerTitle, LinearLayout.LayoutParams(0, dp(52), 1f))
        header.addView(label("LOCAL WORKSPACE  •  ANDROID", 11f, textMuted))
        root.addView(header)

        val body = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        val sidebar = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.TOP or Gravity.CENTER_HORIZONTAL
            setPadding(dp(5), dp(12), dp(5), dp(8))
            setBackgroundColor(Color.rgb(19, 27, 39))
        }
        nav(sidebar, "⌂", "Home") { showHome() }
        nav(sidebar, "▧", "Scene") { showScene() }
        nav(sidebar, "✎", "Code") { showCode() }
        nav(sidebar, "▤", "Files") { showFiles() }
        nav(sidebar, "▶", "Build") { showBuild() }
        body.addView(sidebar, LinearLayout.LayoutParams(dp(76), -1))

        content = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(14), dp(12), dp(14), dp(12))
        }
        body.addView(content, LinearLayout.LayoutParams(0, -1, 1f))
        root.addView(body, LinearLayout.LayoutParams(-1, 0, 1f))
        setContentView(root)
    }

    private fun nav(sidebar: LinearLayout, glyph: String, caption: String, action: () -> Unit) {
        val box = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            setPadding(0, dp(8), 0, dp(8))
            setOnClickListener { action() }
        }
        box.addView(label(glyph, 23f, accent))
        box.addView(label(caption, 10f, textMuted))
        sidebar.addView(box, LinearLayout.LayoutParams(-1, dp(62)))
    }

    private fun label(value: String, size: Float, color: Int = textMain): TextView =
        TextView(this).apply {
            text = value
            textSize = size
            setTextColor(color)
            gravity = Gravity.CENTER_VERTICAL
        }

    private fun heading(value: String, size: Float = 24f): TextView =
        TextView(this).apply {
            text = value
            textSize = size
            typeface = Typeface.DEFAULT_BOLD
            setTextColor(textMain)
            setPadding(0, dp(4), 0, dp(5))
        }

    private fun actionButton(value: String, action: () -> Unit): Button =
        Button(this).apply {
            text = value
            isAllCaps = false
            textSize = 12f
            setTextColor(textMain)
            setBackgroundColor(Color.rgb(53, 78, 111))
            setOnClickListener { action() }
        }

    private fun sectionCard(title: String, description: String, action: () -> Unit): View {
        val box = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(16), dp(12), dp(16), dp(12))
            setBackgroundColor(panel)
            setOnClickListener { action() }
        }
        box.addView(heading(title, 17f))
        box.addView(TextView(this).apply {
            text = description
            textSize = 12f
            setTextColor(textMuted)
        })
        return box
    }

    private fun resetScreen(title: String) {
        headerTitle.text = "PC GAME STUDIO  /  $title"
        content.removeAllViews()
    }

    private fun showHome() {
        resetScreen("WORKSPACE")
        content.addView(heading("Добро пожаловать"))
        content.addView(label("Создавай игровые проекты прямо на Android.", 14f, textMuted))
        content.addView(label("ТЕКУЩИЙ ПРОЕКТ", 11f, accent).apply {
            setPadding(0, dp(18), 0, dp(5))
        })
        content.addView(heading(project.name, 22f))
        content.addView(label("${project.objects.size} объектов сцены  •  локальное сохранение", 12f, textMuted))
        val grid = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        val row1 = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        row1.addView(sectionCard("＋  Новый проект", "Создать пустую игровую заготовку") { createProject() },
            LinearLayout.LayoutParams(0, dp(100), 1f).apply { setMargins(0, dp(12), dp(6), dp(6)) })
        row1.addView(sectionCard("▧  Редактор сцен", "Добавляй и перемещай 3D-объекты") { showScene() },
            LinearLayout.LayoutParams(0, dp(100), 1f).apply { setMargins(dp(6), dp(12), 0, dp(6)) })
        grid.addView(row1)
        val row2 = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        row2.addView(sectionCard("⌨  Редактор кода", "Пиши и сохраняй JavaScript") { showCode() },
            LinearLayout.LayoutParams(0, dp(100), 1f).apply { setMargins(0, dp(6), dp(6), dp(6)) })
        row2.addView(sectionCard("▤  Файлы проекта", "Открывай сохранённые проекты") { showFiles() },
            LinearLayout.LayoutParams(0, dp(100), 1f).apply { setMargins(dp(6), dp(6), 0, dp(6)) })
        grid.addView(row2)
        content.addView(grid)
        content.addView(heading("Быстрые действия", 16f).apply { setPadding(0, dp(16), 0, dp(4)) })
        val actions = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        actions.addView(actionButton("Сохранить") { saveProject() })
        actions.addView(actionButton("Экспорт проекта") { shareProject() })
        actions.addView(actionButton("Сборка APK") { showBuild() })
        content.addView(actions)
        content.addView(TextView(this).apply {
            text = "Это лёгкая Android-среда разработки с собственным рабочим столом. Она не запускает Windows или настольный Unity Editor."
            textSize = 11f
            setTextColor(textMuted)
            setPadding(0, dp(18), 0, 0)
        })
    }

    private fun createProject() {
        val input = EditText(this).apply {
            hint = "Например, My 3D Adventure"
            setSingleLine(true)
            setText("My First Game")
        }
        AlertDialog.Builder(this)
            .setTitle("Новый игровой проект")
            .setMessage("Проект будет храниться локально на телефоне.")
            .setView(input)
            .setNegativeButton("Отмена", null)
            .setPositiveButton("Создать") { _, _ ->
                val name = input.text.toString().trim().ifBlank { "My First Game" }
                project = StudioProject(name = name)
                project.objects.add(SceneObject("camera-1", "Main Camera", "Camera", 0f, 1f, 5f))
                project.objects.add(SceneObject("light-1", "Directional Light", "Light", 0f, 3f, 0f))
                project.objects.add(SceneObject("cube-1", "Cube", "Cube", 0f, 0f, 0f, 1f, 0f, 0))
                selectedIndex = 2
                saveProject()
                showHome()
            }
            .show()
    }

    private fun showScene() {
        resetScreen("SCENE EDITOR")
        val tools = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        tools.addView(actionButton("+ Cube") { addObject("Cube") })
        tools.addView(actionButton("+ Sphere") { addObject("Sphere") })
        tools.addView(actionButton("+ Plane") { addObject("Plane") })
        tools.addView(actionButton("+ Light") { addObject("Light") })
        tools.addView(actionButton("Delete") { deleteSelected() })
        tools.addView(actionButton("Save") { saveProject() })
        val toolScroll = android.widget.HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            addView(tools)
        }
        content.addView(toolScroll)

        val workspace = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, dp(8), 0, 0)
        }
        val objectPanel = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(6), dp(6), dp(6), dp(6))
            setBackgroundColor(Color.rgb(20, 28, 40))
        }
        objectPanel.addView(label("OBJECTS", 11f, accent))
        project.objects.forEachIndexed { index, item ->
            val button = actionButton((if (index == selectedIndex) "▸ " else "") + item.name) {
                selectedIndex = index
                showScene()
            }
            objectPanel.addView(button, LinearLayout.LayoutParams(-1, dp(42)))
        }
        workspace.addView(ScrollView(this).apply { addView(objectPanel) },
            LinearLayout.LayoutParams(dp(170), -1))

        val center = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(10, 17, 27))
        }
        val viewport = SceneViewport(this, { project.objects }, { selectedIndex }) { index ->
            selectedIndex = index
            showScene()
        }
        center.addView(viewport, LinearLayout.LayoutParams(-1, 0, 1f))
        center.addView(label("Перетаскивай для вращения вида • касайся объекта для выбора", 10f, textMuted).apply {
            setPadding(dp(8), dp(4), dp(8), dp(4))
        })
        workspace.addView(center, LinearLayout.LayoutParams(0, -1, 1f))
        val properties = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(8), dp(6), dp(8), dp(6))
            setBackgroundColor(Color.rgb(20, 28, 40))
        }
        properties.addView(label("INSPECTOR", 11f, accent))
        val selected = project.objects.getOrNull(selectedIndex)
        properties.addView(TextView(this).apply {
            text = selected?.let { "${it.name}\n${it.type}\nX ${it.x}  Y ${it.y}  Z ${it.z}" } ?: "Объект не выбран"
            textSize = 12f
            setTextColor(textMain)
            setPadding(0, dp(12), 0, dp(12))
        })
        properties.addView(actionButton("Изменить") { editSelected() })
        properties.addView(actionButton("Дублировать") { duplicateSelected() })
        workspace.addView(properties, LinearLayout.LayoutParams(dp(168), -1))
        content.addView(workspace, LinearLayout.LayoutParams(-1, 0, 1f))
    }

    private fun addObject(type: String) {
        if (project.objects.size >= 300) {
            Toast.makeText(this, "Лимит сцены — 300 объектов", Toast.LENGTH_SHORT).show()
            return
        }
        val index = project.objects.count { it.type == type } + 1
        project.objects.add(SceneObject(
            id = "obj-${System.currentTimeMillis()}",
            name = "$type $index",
            type = type,
            x = ((project.objects.size % 5) - 2).toFloat(),
            y = if (type == "Light") 2f else 0f,
            z = -((project.objects.size / 5) % 5).toFloat()
        ))
        selectedIndex = project.objects.lastIndex
        showScene()
    }

    private fun deleteSelected() {
        if (selectedIndex !in project.objects.indices) {
            Toast.makeText(this, "Сначала выбери объект", Toast.LENGTH_SHORT).show()
            return
        }
        project.objects.removeAt(selectedIndex)
        selectedIndex = (selectedIndex - 1).coerceAtMost(project.objects.lastIndex)
        showScene()
    }

    private fun duplicateSelected() {
        val item = project.objects.getOrNull(selectedIndex) ?: return
        val copy = item.copy(
            id = "obj-${System.currentTimeMillis()}",
            name = item.name + " Copy",
            x = item.x + 0.6f,
            z = item.z + 0.6f
        )
        project.objects.add(copy)
        selectedIndex = project.objects.lastIndex
        showScene()
    }

    private fun editSelected() {
        val item = project.objects.getOrNull(selectedIndex) ?: run {
            Toast.makeText(this, "Выбери объект в сцене", Toast.LENGTH_SHORT).show()
            return
        }
        val fields = listOf(
            EditText(this).apply { hint = "X"; setText(item.x.toString()) },
            EditText(this).apply { hint = "Y"; setText(item.y.toString()) },
            EditText(this).apply { hint = "Z"; setText(item.z.toString()) },
            EditText(this).apply { hint = "Scale"; setText(item.scale.toString()) }
        )
        val box = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(18), 0, dp(18), 0)
        }
        fields.forEach { field ->
            field.inputType = android.text.InputType.TYPE_CLASS_NUMBER or
                android.text.InputType.TYPE_NUMBER_FLAG_DECIMAL or
                android.text.InputType.TYPE_NUMBER_FLAG_SIGNED
            box.addView(field)
        }
        AlertDialog.Builder(this)
            .setTitle("Свойства: ${item.name}")
            .setView(box)
            .setNegativeButton("Отмена", null)
            .setPositiveButton("Применить") { _, _ ->
                try {
                    item.x = fields[0].text.toString().toFloat()
                    item.y = fields[1].text.toString().toFloat()
                    item.z = fields[2].text.toString().toFloat()
                    item.scale = fields[3].text.toString().toFloat().coerceIn(0.1f, 10f)
                    saveProject()
                    showScene()
                } catch (_: Exception) {
                    Toast.makeText(this, "Введи корректные числовые значения", Toast.LENGTH_LONG).show()
                }
            }
            .show()
    }

    private fun showCode() {
        resetScreen("CODE EDITOR")
        content.addView(heading("main.js", 18f))
        content.addView(label("JavaScript • исходный код проекта", 12f, textMuted))
        val editor = EditText(this).apply {
            setText(project.script)
            gravity = Gravity.TOP or Gravity.START
            textSize = 13f
            typeface = Typeface.MONOSPACE
            setTextColor(Color.rgb(220, 232, 247))
            setHintTextColor(textMuted)
            setPadding(dp(14), dp(12), dp(14), dp(12))
            setBackgroundColor(Color.rgb(12, 19, 30))
            minLines = 12
            inputType = android.text.InputType.TYPE_CLASS_TEXT or
                android.text.InputType.TYPE_TEXT_FLAG_MULTI_LINE or
                android.text.InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
        }
        content.addView(editor, LinearLayout.LayoutParams(-1, 0, 1f).apply {
            setMargins(0, dp(10), 0, dp(8))
        })
        content.addView(actionButton("Сохранить скрипт") {
            project.script = editor.text.toString()
            saveProject()
            Toast.makeText(this, "Скрипт сохранён в проекте", Toast.LENGTH_SHORT).show()
        })
        content.addView(label("Примечание: редактор пока сохраняет текст скрипта; выполнение JavaScript появится в следующей версии.", 11f, textMuted))
    }

    private fun showFiles() {
        resetScreen("PROJECT FILES")
        content.addView(heading("Файлы и проекты"))
        content.addView(label("Все проекты хранятся в закрытой папке приложения.", 12f, textMuted))
        val list = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        val files = projectsDirectory().listFiles()?.filter { it.isFile && it.extension == "json" }?.sortedByDescending { it.lastModified() }.orEmpty()
        if (files.isEmpty()) {
            list.addView(label("Пока нет сохранённых проектов. Создай проект на главном экране.", 14f, textMuted).apply {
                setPadding(0, dp(20), 0, dp(20))
            })
        }
        files.forEach { file ->
            val row = LinearLayout(this).apply {
                orientation = LinearLayout.HORIZONTAL
                gravity = Gravity.CENTER_VERTICAL
                setPadding(dp(10), dp(8), dp(6), dp(8))
                setBackgroundColor(panel)
            }
            row.addView(TextView(this).apply {
                text = file.nameWithoutExtension
                textSize = 14f
                setTextColor(textMain)
            }, LinearLayout.LayoutParams(0, dp(44), 1f))
            row.addView(actionButton("Открыть") {
                loadProject(file)
                showHome()
            })
            list.addView(row, LinearLayout.LayoutParams(-1, dp(60)).apply { setMargins(0, dp(6), 0, 0) })
        }
        val scroll = ScrollView(this).apply { addView(list) }
        content.addView(scroll, LinearLayout.LayoutParams(-1, 0, 1f))
        content.addView(actionButton("Экспортировать текущий проект") { shareProject() })
    }

    private fun showBuild() {
        resetScreen("ANDROID BUILD")
        content.addView(heading("Сборка Android"))
        content.addView(label("PC Game Studio сохраняет редактируемые проекты на телефоне. Для сборки установочного APK нужен Android SDK и Gradle.", 14f, textMuted))
        val buildCard = sectionCard("DEBUG APK", "Проект настроен для автоматической сборки через GitHub Actions.") {}
        content.addView(buildCard, LinearLayout.LayoutParams(-1, dp(100)).apply {
            setMargins(0, dp(14), 0, dp(8))
        })
        content.addView(label("После успешной сборки файл PC-Game-Studio-debug.apk будет доступен во вкладке Actions → Artifacts репозитория.", 12f, textMain))
        content.addView(actionButton("Сохранить проект перед сборкой") { saveProject() })
        content.addView(label("Важно: это приложение не эмулирует Windows и не запускает настольные версии Unity или Unreal. Это собственная облегчённая среда разработки для Android.", 11f, textMuted).apply {
            setPadding(0, dp(18), 0, 0)
        })
    }

    private fun projectsDirectory(): File = File(filesDir, "projects").apply { mkdirs() }

    private fun fileFor(name: String): File {
        val slug = name.lowercase(Locale.ROOT).replace(Regex("[^a-z0-9_-]+"), "-").trim('-').ifBlank { "project-${System.currentTimeMillis()}" }
        return File(projectsDirectory(), "$slug.json")
    }

    private fun saveProject() {
        try {
            val rootJson = JSONObject()
                .put("schema", "pc-game-studio/project-v1")
                .put("name", project.name)
                .put("script", project.script)
            val array = JSONArray()
            project.objects.forEach { item ->
                array.put(JSONObject()
                    .put("id", item.id).put("name", item.name).put("type", item.type)
                    .put("x", item.x.toDouble()).put("y", item.y.toDouble()).put("z", item.z.toDouble())
                    .put("scale", item.scale.toDouble()).put("rotation", item.rotation.toDouble())
                    .put("material", item.material))
            }
            rootJson.put("objects", array)
            fileFor(project.name).writeText(rootJson.toString(2), Charsets.UTF_8)
            getSharedPreferences("pc-game-studio", MODE_PRIVATE).edit()
                .putString("last_project", project.name).apply()
            Toast.makeText(this, "Проект сохранён на телефоне", Toast.LENGTH_SHORT).show()
        } catch (error: Exception) {
            Toast.makeText(this, "Ошибка сохранения: ${error.message}", Toast.LENGTH_LONG).show()
        }
    }

    private fun loadLastProject() {
        val name = getSharedPreferences("pc-game-studio", MODE_PRIVATE).getString("last_project", null) ?: return
        val file = fileFor(name)
        if (file.exists()) loadProject(file)
    }

    private fun loadProject(file: File) {
        try {
            val json = JSONObject(file.readText(Charsets.UTF_8))
            require(json.optString("schema") == "pc-game-studio/project-v1") { "Неподдерживаемый формат проекта" }
            val loaded = StudioProject(
                name = json.optString("name", file.nameWithoutExtension),
                script = json.optString("script", StudioProject.DEFAULT_SCRIPT)
            )
            val array = json.optJSONArray("objects") ?: JSONArray()
            require(array.length() <= 300) { "В проекте слишком много объектов" }
            for (i in 0 until array.length()) {
                val item = array.getJSONObject(i)
                loaded.objects.add(SceneObject(
                    id = item.optString("id", "obj-$i"),
                    name = item.optString("name", "Object $i"),
                    type = item.optString("type", "Cube"),
                    x = item.optDouble("x", 0.0).toFloat(),
                    y = item.optDouble("y", 0.0).toFloat(),
                    z = item.optDouble("z", 0.0).toFloat(),
                    scale = item.optDouble("scale", 1.0).toFloat().coerceIn(0.1f, 10f),
                    rotation = item.optDouble("rotation", 0.0).toFloat(),
                    material = item.optInt("material", 0)
                ))
            }
            project = loaded
            selectedIndex = project.objects.lastIndex
            getSharedPreferences("pc-game-studio", MODE_PRIVATE).edit()
                .putString("last_project", project.name).apply()
            Toast.makeText(this, "Открыт проект: ${project.name}", Toast.LENGTH_SHORT).show()
        } catch (error: Exception) {
            Toast.makeText(this, "Не удалось открыть проект: ${error.message}", Toast.LENGTH_LONG).show()
        }
    }

    private fun shareProject() {
        try {
            val file = fileFor(project.name)
            if (!file.exists()) saveProject()
            val share = Intent(Intent.ACTION_SEND).apply {
                type = "application/json"
                putExtra(Intent.EXTRA_SUBJECT, "PC Game Studio — ${project.name}")
                putExtra(Intent.EXTRA_TEXT, file.readText(Charsets.UTF_8))
            }
            startActivity(Intent.createChooser(share, "Экспорт проекта"))
        } catch (error: Exception) {
            Toast.makeText(this, "Не удалось экспортировать проект: ${error.message}", Toast.LENGTH_LONG).show()
        }
    }
}

private class SceneViewport(
    context: Context,
    private val objects: () -> List<SceneObject>,
    private val selection: () -> Int,
    private val onSelect: (Int) -> Unit
) : View(context) {
    private val fill = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }
    private val stroke = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE; strokeWidth = 2f }
    private val text = Paint(Paint.ANTI_ALIAS_FLAG).apply { textSize = 12f; color = Color.WHITE }
    private var orbit = 0.55f
    private var downX = 0f
    private var downY = 0f
    private var moved = false

    private fun dp(value: Float): Float = value * resources.displayMetrics.density

    private fun point(x: Float, y: Float, z: Float): PointF {
        val c = cos(orbit)
        val s = sin(orbit)
        val rx = x * c - z * s
        val rz = x * s + z * c
        return PointF(width / 2f + (rx - rz) * dp(34f),
            height * 0.56f + (rx + rz) * dp(17f) - y * dp(52f))
    }

    override fun onDraw(canvas: Canvas) {
        super.onDraw(canvas)
        canvas.drawColor(Color.rgb(10, 17, 27))
        stroke.color = Color.rgb(44, 60, 79)
        stroke.strokeWidth = dp(1f)
        for (i in -9..9) {
            val a = point(i.toFloat(), -0.5f, -9f)
            val b = point(i.toFloat(), -0.5f, 9f)
            canvas.drawLine(a.x, a.y, b.x, b.y, stroke)
            val c = point(-9f, -0.5f, i.toFloat())
            val d = point(9f, -0.5f, i.toFloat())
            canvas.drawLine(c.x, c.y, d.x, d.y, stroke)
        }
        canvas.drawCircle(width / 2f, height * 0.56f, dp(3f), fill.apply { color = Color.WHITE })
        val items = objects()
        items.forEachIndexed { index, item -> drawObject(canvas, item, index == selection()) }
        fill.color = Color.rgb(153, 171, 194)
        text.color = Color.rgb(153, 171, 194)
        canvas.drawText("3D SCENE  •  ${items.size} OBJECTS", dp(10f), dp(20f), text)
    }

    private fun drawObject(canvas: Canvas, item: SceneObject, selected: Boolean) {
        val p = point(item.x, item.y, item.z)
        val size = dp(23f * item.scale.coerceIn(0.2f, 4f))
        val color = when (item.material % 5) {
            1 -> Color.rgb(49, 171, 207)
            2 -> Color.rgb(95, 188, 122)
            3 -> Color.rgb(177, 115, 220)
            4 -> Color.rgb(224, 163, 72)
            else -> Color.rgb(91, 139, 218)
        }
        fill.color = color
        when (item.type) {
            "Sphere" -> {
                canvas.drawCircle(p.x, p.y - size, size * 0.78f, fill)
                fill.color = Color.argb(80, 255, 255, 255)
                canvas.drawCircle(p.x - size * 0.24f, p.y - size * 1.25f, size * 0.2f, fill)
            }
            "Plane" -> {
                val path = Path().apply {
                    moveTo(p.x, p.y - size * 0.2f)
                    lineTo(p.x + size, p.y - size * 0.65f)
                    lineTo(p.x, p.y - size * 1.1f)
                    lineTo(p.x - size, p.y - size * 0.65f)
                    close()
                }
                canvas.drawPath(path, fill)
            }
            "Light" -> {
                canvas.drawCircle(p.x, p.y - size, size * 0.42f, fill)
                stroke.color = Color.rgb(255, 205, 91)
                for (i in 0 until 8) {
                    val a = i * Math.PI / 4.0
                    canvas.drawLine(
                        p.x + cos(a).toFloat() * size * 0.62f,
                        p.y - size + sin(a).toFloat() * size * 0.62f,
                        p.x + cos(a).toFloat() * size,
                        p.y - size + sin(a).toFloat() * size,
                        stroke
                    )
                }
            }
            "Camera" -> {
                fill.color = Color.rgb(123, 145, 171)
                canvas.drawRoundRect(p.x - size * 0.8f, p.y - size * 1.2f,
                    p.x + size * 0.8f, p.y - size * 0.4f, dp(4f), dp(4f), fill)
                canvas.drawCircle(p.x, p.y - size * 0.8f, size * 0.22f, stroke)
            }
            else -> {
                val top = PointF(p.x, p.y - size * 1.65f)
                val left = PointF(p.x - size, p.y - size * 1.1f)
                val right = PointF(p.x + size, p.y - size * 1.1f)
                val front = PointF(p.x, p.y - size * 0.55f)
                val bottomLeft = PointF(p.x - size, p.y - size * 0.12f)
                val bottomRight = PointF(p.x + size, p.y - size * 0.12f)
                val bottom = PointF(p.x, p.y + size * 0.35f)
                val leftFace = Path().apply {
                    moveTo(left.x, left.y); lineTo(front.x, front.y); lineTo(bottom.x, bottom.y)
                    lineTo(bottomLeft.x, bottomLeft.y); close()
                }
                fill.color = Color.rgb(Color.red(color) / 2, Color.green(color) / 2, Color.blue(color) / 2)
                canvas.drawPath(leftFace, fill)
                val rightFace = Path().apply {
                    moveTo(front.x, front.y); lineTo(right.x, right.y); lineTo(bottomRight.x, bottomRight.y)
                    lineTo(bottom.x, bottom.y); close()
                }
                fill.color = Color.rgb(Color.red(color) / 3, Color.green(color) / 3, Color.blue(color) / 3)
                canvas.drawPath(rightFace, fill)
                val topFace = Path().apply {
                    moveTo(top.x, top.y); lineTo(left.x, left.y); lineTo(front.x, front.y)
                    lineTo(right.x, right.y); close()
                }
                fill.color = color
                canvas.drawPath(topFace, fill)
            }
        }
        if (selected) {
            stroke.color = Color.rgb(255, 205, 75)
            stroke.strokeWidth = dp(2f)
            canvas.drawCircle(p.x, p.y - size * 0.8f, size * 1.38f, stroke)
            fill.color = Color.WHITE
            text.color = Color.WHITE
            canvas.drawText(item.name, p.x + size, p.y - size * 1.5f, text)
        }
    }

    override fun onTouchEvent(event: MotionEvent): Boolean {
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                downX = event.x
                downY = event.y
                moved = false
                return true
            }
            MotionEvent.ACTION_MOVE -> {
                val dx = event.x - downX
                if (kotlin.math.abs(dx) > dp(3f)) moved = true
                if (moved) {
                    orbit += dx / width.coerceAtLeast(1) * 2.4f
                    downX = event.x
                    invalidate()
                }
                return true
            }
            MotionEvent.ACTION_UP -> {
                if (!moved) {
                    val nearest = objects().mapIndexed { index, item ->
                        val p = point(item.x, item.y, item.z)
                        val d = kotlin.math.hypot((p.x - event.x).toDouble(), (p.y - dp(22f) - event.y).toDouble())
                        index to d
                    }.minByOrNull { it.second }
                    if (nearest != null && nearest.second < dp(65f)) onSelect(nearest.first)
                }
                performClick()
                return true
            }
        }
        return true
    }

    override fun performClick(): Boolean {
        super.performClick()
        return true
    }
}
