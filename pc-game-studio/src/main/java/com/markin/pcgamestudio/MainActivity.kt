package com.markin.pcgamestudio

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.content.Intent
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Path
import android.graphics.LinearGradient
import android.graphics.Shader
import android.graphics.RectF
import android.graphics.drawable.GradientDrawable
import android.graphics.PointF
import android.graphics.Typeface
import android.database.Cursor
import android.os.Bundle
import android.os.SystemClock
import android.provider.OpenableColumns
import android.view.Gravity
import android.view.MotionEvent
import android.view.ScaleGestureDetector
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.TextClock
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.RandomAccessFile
import java.util.UUID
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

private data class SceneSnapshot(
    val objects: List<SceneObject>,
    val selectedIndex: Int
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
    private lateinit var desktop: FrameLayout
    private lateinit var appWindow: LinearLayout
    private lateinit var startMenu: LinearLayout
    private lateinit var startMenuProjectLabel: TextView
    private var openCodeEditor: EditText? = null
    private var selectedExeUri: android.net.Uri? = null
    private var selectedExeFile: File? = null
    private var selectedExeName: String = ""
    private var windowExpanded = false
    private var windowX = 0
    private var windowY = 0
    private var project = StudioProject().apply {
        objects.add(SceneObject("camera-1", "Main Camera", "Camera", 0f, 1f, 5f))
        objects.add(SceneObject("light-1", "Directional Light", "Light", 0f, 3f, 0f))
        objects.add(SceneObject("cube-1", "Cube", "Cube"))
    }
    private var selectedIndex = 2
    private val undoHistory = mutableListOf<SceneSnapshot>()
    private val redoHistory = mutableListOf<SceneSnapshot>()
    private val maxHistoryEntries = 30
    private val accent = Color.rgb(87, 164, 255)
    private val surface = Color.rgb(26, 34, 48)
    private val panel = Color.rgb(34, 45, 62)
    private val textMain = Color.rgb(237, 243, 250)
    private val textMuted = Color.rgb(155, 172, 194)

    @Deprecated("Handled to return to the desktop before leaving the app")
    override fun onBackPressed() {
        when {
            startMenu.visibility == View.VISIBLE -> startMenu.visibility = View.GONE
            appWindow.visibility == View.VISIBLE -> {
                saveOpenCodeEditor()
                showDesktop()
            }
            else -> super.onBackPressed()
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = Color.rgb(13, 19, 29)
        window.navigationBarColor = Color.rgb(13, 19, 29)
        enterImmersiveMode()
        selectedExeUri = getSharedPreferences("pc-game-studio", MODE_PRIVATE)
            .getString("last_exe_uri", null)?.let { runCatching { android.net.Uri.parse(it) }.getOrNull() }
        selectedExeName = getSharedPreferences("pc-game-studio", MODE_PRIVATE)
            .getString("last_exe_name", "").orEmpty()
        selectedExeFile = getSharedPreferences("pc-game-studio", MODE_PRIVATE)
            .getString("last_exe_path", null)?.let { path ->
                runCatching {
                    val candidate = File(path).canonicalFile
                    val base = File(filesDir, "windows-programs").canonicalFile
                    candidate.takeIf { it.isFile && it.parentFile == base }
                }.getOrNull()
            }
        if (selectedExeFile == null) selectedExeName = ""
        recoverProjectBackups()
        loadLastProject()
        buildShell()
        showDesktop()
    }

    override fun onPause() {
        saveOpenCodeEditor()
        super.onPause()
    }

    private fun enterImmersiveMode() {
        @Suppress("DEPRECATION")
        window.decorView.systemUiVisibility = (
            View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or
                View.SYSTEM_UI_FLAG_FULLSCREEN or
                View.SYSTEM_UI_FLAG_HIDE_NAVIGATION or
                View.SYSTEM_UI_FLAG_LAYOUT_STABLE or
                View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN or
                View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
            )
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) enterImmersiveMode()
    }

    private fun dp(value: Int): Int = (value * resources.displayMetrics.density).toInt()

    private fun buildShell() {
        root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(9, 17, 31))
        }

        desktop = FrameLayout(this)
        desktop.addView(DesktopWallpaperView(this), FrameLayout.LayoutParams(-1, -1))

        val desktopBrand = TextView(this).apply {
            text = "PC GAME STUDIO  /  DESKTOP"
            textSize = 11f
            letterSpacing = 0.12f
            typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.argb(205, 235, 245, 255))
            setPadding(dp(12), dp(8), dp(12), dp(8))
            setBackgroundColor(Color.argb(70, 5, 14, 28))
        }
        desktop.addView(desktopBrand, FrameLayout.LayoutParams(
            -2, dp(34), Gravity.TOP or Gravity.END
        ).apply { setMargins(0, dp(10), dp(14), 0) })

        val shortcuts = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.TOP or Gravity.CENTER_HORIZONTAL
            setPadding(dp(5), dp(8), dp(5), dp(8))
        }
        addDesktopShortcut(shortcuts, "▧", "Мои проекты") {
            launchDesktopApp("PROJECTS") { showHome() }
        }
        addDesktopShortcut(shortcuts, "◇", "3D Scene") {
            launchDesktopApp("SCENE EDITOR") { showScene() }
        }
        addDesktopShortcut(shortcuts, "</>", "Код") {
            launchDesktopApp("CODE EDITOR") { showCode() }
        }
        addDesktopShortcut(shortcuts, "▤", "Файлы") {
            launchDesktopApp("FILE EXPLORER") { showFiles() }
        }
        addDesktopShortcut(shortcuts, "⚙", "Сборка") {
            launchDesktopApp("ANDROID BUILD") { showBuild() }
        }
        addDesktopShortcut(shortcuts, "▣", "Windows EXE") {
            launchDesktopApp("WINDOWS PROGRAMS") { showWindowsPrograms() }
        }
        desktop.addView(shortcuts, FrameLayout.LayoutParams(
            dp(86), -2, Gravity.TOP or Gravity.START
        ).apply { setMargins(dp(8), dp(13), 0, dp(8)) })

        appWindow = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(24, 33, 48))
            elevation = dp(18).toFloat()
            visibility = View.GONE
        }
        val titleBar = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(10), 0, dp(5), 0)
            setBackgroundColor(Color.rgb(21, 31, 47))
        }
        val windowMark = TextView(this).apply {
            text = "◈"
            textSize = 18f
            setTextColor(accent)
            gravity = Gravity.CENTER
        }
        titleBar.addView(windowMark, LinearLayout.LayoutParams(dp(28), dp(42)))
        attachWindowDrag(windowMark)
        headerTitle = TextView(this).apply {
            text = "PC GAME STUDIO"
            textSize = 12f
            typeface = Typeface.DEFAULT_BOLD
            setTextColor(textMain)
            gravity = Gravity.CENTER_VERTICAL
            contentDescription = "Зажми и перетащи, чтобы переместить окно"
        }
        titleBar.addView(headerTitle, LinearLayout.LayoutParams(0, dp(42), 1f))
        attachWindowDrag(headerTitle)
        titleBar.addView(windowControl("—", "Свернуть") {
            saveOpenCodeEditor()
            appWindow.visibility = View.GONE
        })
        titleBar.addView(windowControl("□", "Развернуть") {
            windowExpanded = !windowExpanded
            updateWindowBounds()
        })
        titleBar.addView(windowControl("×", "Закрыть") {
            saveOpenCodeEditor()
            appWindow.visibility = View.GONE
            windowExpanded = false
            updateWindowBounds()
        }.apply {
            setTextColor(Color.rgb(255, 145, 145))
        })
        appWindow.addView(titleBar, LinearLayout.LayoutParams(-1, dp(44)))

        content = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(12), dp(10), dp(12), dp(10))
            setBackgroundColor(Color.rgb(26, 34, 48))
        }
        appWindow.addView(content, LinearLayout.LayoutParams(-1, 0, 1f))
        desktop.addView(appWindow, FrameLayout.LayoutParams(
            -1, -1, Gravity.TOP or Gravity.END
        ).apply {
            leftMargin = dp(112)
            topMargin = dp(48)
            rightMargin = dp(12)
            bottomMargin = dp(12)
        })

        startMenu = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16), dp(14), dp(16), dp(14))
            background = GradientDrawable().apply {
                setColor(Color.rgb(22, 32, 49))
                cornerRadius = dp(16).toFloat()
                setStroke(dp(1), Color.rgb(65, 87, 118))
            }
            elevation = dp(22).toFloat()
            visibility = View.GONE
        }
        startMenu.addView(heading("Добро пожаловать", 19f))
        startMenuProjectLabel = label(project.name, 12f, textMuted)
        startMenu.addView(startMenuProjectLabel)
        startMenu.addView(label("ПРИЛОЖЕНИЯ", 10f, accent).apply {
            setPadding(0, dp(12), 0, dp(5))
        })
        startMenu.addView(startMenuItem("▧   Проекты") {
            launchDesktopApp("PROJECTS") { showHome() }
        })
        startMenu.addView(startMenuItem("◇   Редактор сцен") {
            launchDesktopApp("SCENE EDITOR") { showScene() }
        })
        startMenu.addView(startMenuItem("</>   Редактор кода") {
            launchDesktopApp("CODE EDITOR") { showCode() }
        })
        startMenu.addView(startMenuItem("▤   Проводник") {
            launchDesktopApp("FILE EXPLORER") { showFiles() }
        })
        startMenu.addView(startMenuItem("⚙   Сборка APK") {
            launchDesktopApp("ANDROID BUILD") { showBuild() }
        })
        startMenu.addView(startMenuItem("▣   Windows EXE") {
            launchDesktopApp("WINDOWS PROGRAMS") { showWindowsPrograms() }
        })
        startMenu.addView(startMenuItem("⏻   Рабочий стол") {
            showDesktop()
        })
        desktop.addView(startMenu, FrameLayout.LayoutParams(
            dp(255), -2, Gravity.BOTTOM or Gravity.START
        ).apply { setMargins(dp(10), 0, 0, dp(10)) })

        root.addView(desktop, LinearLayout.LayoutParams(-1, 0, 1f))

        val taskbar = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(8), dp(3), dp(8), dp(3))
            setBackgroundColor(Color.rgb(19, 27, 40))
        }
        val startButton = TextView(this).apply {
            text = "⊞  Пуск"
            textSize = 13f
            typeface = Typeface.DEFAULT_BOLD
            setTextColor(Color.WHITE)
            gravity = Gravity.CENTER
            setPadding(dp(12), 0, dp(12), 0)
            background = GradientDrawable().apply {
                setColor(Color.rgb(43, 76, 116))
                cornerRadius = dp(10).toFloat()
            }
            setOnClickListener { toggleStartMenu() }
        }
        taskbar.addView(startButton, LinearLayout.LayoutParams(-2, dp(40)))
        taskbar.addView(taskbarAppButton("▧", "Проекты") {
            launchDesktopApp("PROJECTS") { showHome() }
        })
        taskbar.addView(taskbarAppButton("◇", "Сцена") {
            launchDesktopApp("SCENE EDITOR") { showScene() }
        })
        taskbar.addView(taskbarAppButton("</>", "Код") {
            launchDesktopApp("CODE EDITOR") { showCode() }
        })
        taskbar.addView(taskbarAppButton("▤", "Файлы") {
            launchDesktopApp("FILE EXPLORER") { showFiles() }
        })
        taskbar.addView(taskbarAppButton("▣", "Windows EXE") {
            launchDesktopApp("WINDOWS PROGRAMS") { showWindowsPrograms() }
        })
        val spacer = View(this)
        taskbar.addView(spacer, LinearLayout.LayoutParams(0, 1, 1f))
        taskbar.addView(TextClock(this).apply {
            format24Hour = "EEE  HH:mm"
            format12Hour = "EEE  h:mm a"
            textSize = 11f
            setTextColor(Color.rgb(218, 228, 241))
            gravity = Gravity.CENTER
            setPadding(dp(8), 0, dp(8), 0)
        }, LinearLayout.LayoutParams(-2, dp(40)))
        root.addView(taskbar, LinearLayout.LayoutParams(-1, dp(50)))

        setContentView(root)
        desktop.post {
            if (windowX == 0) windowX = dp(98)
            if (windowY == 0) windowY = dp(30)
            updateWindowBounds()
        }
    }

    private fun attachWindowDrag(handle: View) {
        var downRawX = 0f
        var downRawY = 0f
        var downLeft = 0
        var downTop = 0
        handle.setOnTouchListener { _, event ->
            val params = appWindow.layoutParams as? FrameLayout.LayoutParams
                ?: return@setOnTouchListener false
            when (event.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    if (windowExpanded || appWindow.visibility != View.VISIBLE) {
                        false
                    } else {
                        downRawX = event.rawX
                        downRawY = event.rawY
                        downLeft = params.leftMargin
                        downTop = params.topMargin
                        appWindow.bringToFront()
                        true
                    }
                }
                MotionEvent.ACTION_MOVE -> {
                    if (windowExpanded) {
                        false
                    } else {
                        val maxLeft = (desktop.width - appWindow.width).coerceAtLeast(0)
                        val maxTop = (desktop.height - appWindow.height).coerceAtLeast(0)
                        windowX = (downLeft + event.rawX - downRawX).toInt().coerceIn(0, maxLeft)
                        windowY = (downTop + event.rawY - downRawY).toInt().coerceIn(0, maxTop)
                        params.gravity = Gravity.TOP or Gravity.START
                        params.leftMargin = windowX
                        params.topMargin = windowY
                        appWindow.layoutParams = params
                        true
                    }
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> !windowExpanded
                else -> !windowExpanded
            }
        }
    }

    private fun saveOpenCodeEditor() {
        val editor = openCodeEditor ?: return
        project.script = editor.text?.toString().orEmpty()
        openCodeEditor = null
        saveProject(showToast = false)
    }

    private fun windowControl(symbol: String, description: String, action: () -> Unit): TextView =
        TextView(this).apply {
            text = symbol
            contentDescription = description
            textSize = 17f
            gravity = Gravity.CENTER
            setTextColor(textMain)
            setOnClickListener { action() }
            setBackgroundColor(Color.TRANSPARENT)
        }.also {
            it.layoutParams = LinearLayout.LayoutParams(dp(38), dp(40))
        }

    private fun addDesktopShortcut(
        container: LinearLayout,
        glyph: String,
        caption: String,
        action: () -> Unit
    ) {
        val shortcut = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            setPadding(dp(3), dp(6), dp(3), dp(6))
            isClickable = true
            isFocusable = true
            setOnClickListener { action() }
            background = GradientDrawable().apply {
                setColor(Color.TRANSPARENT)
                cornerRadius = dp(8).toFloat()
            }
        }
        val icon = TextView(this).apply {
            text = glyph
            textSize = 24f
            gravity = Gravity.CENTER
            setTextColor(Color.WHITE)
            background = GradientDrawable(
                GradientDrawable.Orientation.TL_BR,
                intArrayOf(Color.rgb(55, 119, 181), Color.rgb(37, 68, 112))
            ).apply {
                cornerRadius = dp(12).toFloat()
                setStroke(dp(1), Color.argb(100, 200, 225, 255))
            }
        }
        shortcut.addView(icon, LinearLayout.LayoutParams(dp(34), dp(32)))
        shortcut.addView(TextView(this).apply {
            text = caption
            textSize = 10f
            gravity = Gravity.CENTER
            setTextColor(Color.WHITE)
            setShadowLayer(dp(2).toFloat(), 0f, dp(1).toFloat(), Color.BLACK)
            maxLines = 2
        }, LinearLayout.LayoutParams(-1, dp(23)))
        container.addView(shortcut, LinearLayout.LayoutParams(-1, dp(60)))
    }

    private fun startMenuItem(title: String, action: () -> Unit): View =
        TextView(this).apply {
            text = title
            textSize = 13f
            setTextColor(textMain)
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(10), 0, dp(10), 0)
            setOnClickListener { action() }
            background = GradientDrawable().apply {
                setColor(Color.TRANSPARENT)
                cornerRadius = dp(8).toFloat()
            }
        }.also {
            it.layoutParams = LinearLayout.LayoutParams(-1, dp(39))
        }

    private fun taskbarAppButton(glyph: String, description: String, action: () -> Unit): TextView =
        TextView(this).apply {
            text = glyph
            contentDescription = description
            textSize = 17f
            gravity = Gravity.CENTER
            setTextColor(Color.rgb(210, 230, 250))
            setOnClickListener { action() }
        }.also {
            it.layoutParams = LinearLayout.LayoutParams(dp(42), dp(42))
        }

    private fun updateWindowBounds() {
        val params = appWindow.layoutParams as FrameLayout.LayoutParams
        params.gravity = Gravity.TOP or Gravity.START
        if (windowExpanded) {
            params.width = -1
            params.height = -1
            params.leftMargin = dp(4)
            params.topMargin = dp(4)
            params.rightMargin = dp(4)
            params.bottomMargin = dp(4)
        } else {
            val availableWidth = desktop.width.takeIf { it > 0 } ?: resources.displayMetrics.widthPixels
            val availableHeight = desktop.height.takeIf { it > 0 } ?: resources.displayMetrics.heightPixels
            params.width = (availableWidth - dp(160)).coerceAtLeast(dp(300))
                .coerceAtMost((availableWidth - dp(8)).coerceAtLeast(dp(1)))
            params.height = (availableHeight - dp(54)).coerceAtLeast(dp(220))
                .coerceAtMost((availableHeight - dp(8)).coerceAtLeast(dp(1)))
            params.leftMargin = windowX.coerceIn(0, (availableWidth - params.width).coerceAtLeast(0))
            params.topMargin = windowY.coerceIn(0, (availableHeight - params.height).coerceAtLeast(0))
            params.rightMargin = 0
            params.bottomMargin = 0
            windowX = params.leftMargin
            windowY = params.topMargin
        }
        appWindow.layoutParams = params
    }

    private fun launchDesktopApp(title: String, render: () -> Unit) {
        saveOpenCodeEditor()
        startMenu.visibility = View.GONE
        appWindow.visibility = View.VISIBLE
        windowExpanded = false
        updateWindowBounds()
        appWindow.bringToFront()
        headerTitle.text = "PC GAME STUDIO  /  $title"
        content.removeAllViews()
        render()
    }

    private fun toggleStartMenu() {
        startMenu.visibility = if (startMenu.visibility == View.VISIBLE) View.GONE else View.VISIBLE
        if (startMenu.visibility == View.VISIBLE) startMenu.bringToFront()
    }

    private fun showDesktop() {
        saveOpenCodeEditor()
        appWindow.visibility = View.GONE
        startMenu.visibility = View.GONE
        windowExpanded = false
        updateWindowBounds()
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
                val existing = findProjectFile(name) ?: fileFor(name)
                if (existing.exists()) {
                    AlertDialog.Builder(this)
                        .setTitle("Проект уже существует")
                        .setMessage("Файл «${existing.nameWithoutExtension}» уже есть. Заменить его новым пустым проектом?")
                        .setNegativeButton("Отмена", null)
                        .setPositiveButton("Заменить") { _, _ -> createProjectNamed(name) }
                        .show()
                } else {
                    createProjectNamed(name)
                }
            }
            .show()
    }

    private fun createProjectNamed(name: String) {
        project = StudioProject(name = name)
        undoHistory.clear()
        redoHistory.clear()
        project.objects.add(SceneObject("camera-1", "Main Camera", "Camera", 0f, 1f, 5f))
        project.objects.add(SceneObject("light-1", "Directional Light", "Light", 0f, 3f, 0f))
        project.objects.add(SceneObject("cube-1", "Cube", "Cube"))
        selectedIndex = 2
        saveProject()
        if (::startMenuProjectLabel.isInitialized) startMenuProjectLabel.text = project.name
        showHome()
    }

    private fun showScene() {
        resetScreen("SCENE EDITOR")
        val compact = resources.configuration.screenWidthDp < 620
        val tools = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        tools.addView(actionButton("+ Cube") { addObject("Cube") })
        tools.addView(actionButton("+ Sphere") { addObject("Sphere") })
        tools.addView(actionButton("+ Plane") { addObject("Plane") })
        tools.addView(actionButton("+ Light") { addObject("Light") })
        tools.addView(actionButton("↶ Отмена") { undoSceneEdit() })
        tools.addView(actionButton("↷ Повтор") { redoSceneEdit() })
        tools.addView(actionButton("Материал") { chooseSelectedMaterial() })
        tools.addView(actionButton("Delete") { deleteSelected() })
        tools.addView(actionButton("Save") { saveProject() })
        val toolScroll = android.widget.HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            addView(tools)
        }
        content.addView(toolScroll)

        val workspace = LinearLayout(this).apply {
            orientation = if (compact) LinearLayout.VERTICAL else LinearLayout.HORIZONTAL
            setPadding(0, dp(8), 0, 0)
        }
        val objectPanel = LinearLayout(this).apply {
            orientation = if (compact) LinearLayout.HORIZONTAL else LinearLayout.VERTICAL
            setPadding(dp(6), dp(6), dp(6), dp(6))
            setBackgroundColor(Color.rgb(20, 28, 40))
        }
        if (!compact) objectPanel.addView(label("OBJECTS", 11f, accent))
        project.objects.forEachIndexed { index, item ->
            val button = actionButton((if (index == selectedIndex) "▸ " else "") + item.name) {
                selectedIndex = index
                showScene()
            }
            objectPanel.addView(button, LinearLayout.LayoutParams(
                if (compact) -2 else -1, dp(42)
            ).apply {
                if (compact) setMargins(0, 0, dp(5), 0)
            })
        }

        val center = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(10, 17, 27))
        }
        val viewport = SceneViewport(this, { project.objects }, { selectedIndex }) { index ->
            selectedIndex = index
            showScene()
        }
        center.addView(viewport, LinearLayout.LayoutParams(-1, 0, 1f))
        center.addView(label("Вращение: перетаскивание • масштаб: щипок двумя пальцами • выбор: касание", 10f, textMuted).apply {
            setPadding(dp(8), dp(4), dp(8), dp(4))
        })

        val properties = LinearLayout(this).apply {
            orientation = if (compact) LinearLayout.HORIZONTAL else LinearLayout.VERTICAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(dp(8), dp(6), dp(8), dp(6))
            setBackgroundColor(Color.rgb(20, 28, 40))
        }
        val selected = project.objects.getOrNull(selectedIndex)
        properties.addView(TextView(this).apply {
            text = selected?.let {
                "${it.name}\n${it.type} • X ${it.x} Y ${it.y} Z ${it.z}\nScale ${it.scale} • Rotation ${it.rotation}°\nМатериал: ${materialName(it.material)}"
            } ?: "Объект не выбран"
            textSize = if (compact) 10f else 12f
            maxLines = if (compact) 3 else 5
            setTextColor(textMain)
            setPadding(0, dp(6), dp(5), dp(6))
        }, LinearLayout.LayoutParams(if (compact) 0 else -1, -2, if (compact) 1f else 0f))
        properties.addView(actionButton("Изменить") { editSelected() })
        properties.addView(actionButton("Дублировать") { duplicateSelected() })

        if (compact) {
            val objectScroll = android.widget.HorizontalScrollView(this).apply {
                isHorizontalScrollBarEnabled = false
                addView(objectPanel)
            }
            workspace.addView(objectScroll, LinearLayout.LayoutParams(-1, dp(54)))
            workspace.addView(center, LinearLayout.LayoutParams(-1, 0, 1f))
            workspace.addView(properties, LinearLayout.LayoutParams(-1, dp(92)))
        } else {
            workspace.addView(ScrollView(this).apply { addView(objectPanel) },
                LinearLayout.LayoutParams(dp(170), -1))
            workspace.addView(center, LinearLayout.LayoutParams(0, -1, 1f))
            workspace.addView(properties, LinearLayout.LayoutParams(dp(168), -1))
        }
        content.addView(workspace, LinearLayout.LayoutParams(-1, 0, 1f))
    }

    private fun addObject(type: String) {
        if (project.objects.size >= MAX_SCENE_OBJECTS) {
            Toast.makeText(this, "Лимит сцены — $MAX_SCENE_OBJECTS объектов", Toast.LENGTH_SHORT).show()
            return
        }
        val previousObjects = project.objects.map { it.copy() }
        val previousSelection = selectedIndex
        val index = project.objects.count { it.type == type } + 1
        project.objects.add(SceneObject(
            id = UUID.randomUUID().toString(),
            name = "$type $index",
            type = type,
            x = ((project.objects.size % 5) - 2).toFloat(),
            y = if (type == "Light") 2f else 0f,
            z = -((project.objects.size / 5) % 5).toFloat()
        ))
        selectedIndex = project.objects.lastIndex
        if (!persistSceneMutation(previousObjects, previousSelection)) return
        showScene()
    }

    private fun deleteSelected() {
        if (selectedIndex !in project.objects.indices) {
            Toast.makeText(this, "Сначала выбери объект", Toast.LENGTH_SHORT).show()
            return
        }
        val previousObjects = project.objects.map { it.copy() }
        val previousSelection = selectedIndex
        project.objects.removeAt(selectedIndex)
        selectedIndex = (selectedIndex - 1).coerceAtMost(project.objects.lastIndex)
        if (!persistSceneMutation(previousObjects, previousSelection)) return
        showScene()
    }

    private fun materialName(index: Int): String = when (index) {
        1 -> "Стекло"
        2 -> "Трава"
        3 -> "Неон"
        4 -> "Металл"
        else -> "Камень"
    }

    private fun chooseSelectedMaterial() {
        val item = project.objects.getOrNull(selectedIndex) ?: run {
            Toast.makeText(this, "Сначала выбери объект", Toast.LENGTH_SHORT).show()
            return
        }
        val names = arrayOf("Камень", "Стекло", "Трава", "Неон", "Металл")
        AlertDialog.Builder(this)
            .setTitle("Материал: ${item.name}")
            .setSingleChoiceItems(names, item.material) { dialog, which ->
                if (which != item.material) {
                    val previousObjects = project.objects.map { it.copy() }
                    val previousSelection = selectedIndex
                    item.material = which
                    if (!persistSceneMutation(previousObjects, previousSelection)) {
                        dialog.dismiss()
                        return@setSingleChoiceItems
                    }
                    Toast.makeText(this, "Материал: ${materialName(which)}", Toast.LENGTH_SHORT).show()
                }
                dialog.dismiss()
                showScene()
            }
            .setNegativeButton("Отмена", null)
            .show()
    }

    private fun duplicateSelected() {
        if (project.objects.size >= MAX_SCENE_OBJECTS) {
            Toast.makeText(this, "Лимит сцены — $MAX_SCENE_OBJECTS объектов", Toast.LENGTH_SHORT).show()
            return
        }
        val item = project.objects.getOrNull(selectedIndex) ?: return
        val previousObjects = project.objects.map { it.copy() }
        val previousSelection = selectedIndex
        val copy = item.copy(
            id = UUID.randomUUID().toString(),
            name = (item.name + " Copy").take(64),
            x = (item.x + 0.6f).coerceAtMost(1000f),
            z = (item.z + 0.6f).coerceAtMost(1000f)
        )
        project.objects.add(copy)
        selectedIndex = project.objects.lastIndex
        if (!persistSceneMutation(previousObjects, previousSelection)) return
        showScene()
    }

    // Keep scene edits transactional and record only mutations that reached disk successfully.
    private fun persistSceneMutation(previousObjects: List<SceneObject>, previousSelection: Int): Boolean {
        if (saveProject(showToast = false)) {
            undoHistory.add(SceneSnapshot(previousObjects.map { it.copy() }, previousSelection))
            if (undoHistory.size > maxHistoryEntries) undoHistory.removeAt(0)
            redoHistory.clear()
            return true
        }
        project.objects.clear()
        project.objects.addAll(previousObjects.map { it.copy() })
        selectedIndex = previousSelection.coerceAtMost(project.objects.lastIndex)
        showScene()
        return false
    }

    private fun restoreSceneSnapshot(snapshot: SceneSnapshot) {
        project.objects.clear()
        project.objects.addAll(snapshot.objects.map { it.copy() })
        selectedIndex = snapshot.selectedIndex.coerceIn(-1, project.objects.lastIndex)
    }

    private fun undoSceneEdit() {
        val target = undoHistory.removeLastOrNull() ?: run {
            Toast.makeText(this, "Нет действий для отмены", Toast.LENGTH_SHORT).show()
            return
        }
        val current = SceneSnapshot(project.objects.map { it.copy() }, selectedIndex)
        restoreSceneSnapshot(target)
        if (!saveProject(showToast = false)) {
            restoreSceneSnapshot(current)
            undoHistory.add(target)
            Toast.makeText(this, "Не удалось сохранить отмену", Toast.LENGTH_LONG).show()
            return
        }
        redoHistory.add(current)
        if (redoHistory.size > maxHistoryEntries) redoHistory.removeAt(0)
        showScene()
    }

    private fun redoSceneEdit() {
        val target = redoHistory.removeLastOrNull() ?: run {
            Toast.makeText(this, "Нет действий для повтора", Toast.LENGTH_SHORT).show()
            return
        }
        val current = SceneSnapshot(project.objects.map { it.copy() }, selectedIndex)
        restoreSceneSnapshot(target)
        if (!saveProject(showToast = false)) {
            restoreSceneSnapshot(current)
            redoHistory.add(target)
            Toast.makeText(this, "Не удалось сохранить повтор", Toast.LENGTH_LONG).show()
            return
        }
        undoHistory.add(current)
        if (undoHistory.size > maxHistoryEntries) undoHistory.removeAt(0)
        showScene()
    }

    private fun editSelected() {
        val item = project.objects.getOrNull(selectedIndex) ?: run {
            Toast.makeText(this, "Выбери объект в сцене", Toast.LENGTH_SHORT).show()
            return
        }
        val previousObjects = project.objects.map { it.copy() }
        val previousSelection = selectedIndex
        val nameField = EditText(this).apply {
            hint = "Имя объекта"
            setSingleLine(true)
            setText(item.name)
        }
        val fields = listOf(
            EditText(this).apply { hint = "X"; setText(item.x.toString()) },
            EditText(this).apply { hint = "Y"; setText(item.y.toString()) },
            EditText(this).apply { hint = "Z"; setText(item.z.toString()) },
            EditText(this).apply { hint = "Scale"; setText(item.scale.toString()) },
            EditText(this).apply { hint = "Rotation"; setText(item.rotation.toString()) }
        )
        val box = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(18), 0, dp(18), 0)
        }
        box.addView(nameField)
        fields.forEach { field ->
            field.inputType = android.text.InputType.TYPE_CLASS_NUMBER or
                android.text.InputType.TYPE_NUMBER_FLAG_DECIMAL or
                android.text.InputType.TYPE_NUMBER_FLAG_SIGNED
            box.addView(field)
        }
        AlertDialog.Builder(this)
            .setTitle("Свойства: ${item.name}")
            .setView(ScrollView(this).apply { addView(box) })
            .setNegativeButton("Отмена", null)
            .setPositiveButton("Применить") { _, _ ->
                try {
                    val newName = nameField.text.toString().trim()
                    val newX = fields[0].text.toString().toFloat()
                    val newY = fields[1].text.toString().toFloat()
                    val newZ = fields[2].text.toString().toFloat()
                    val newScale = fields[3].text.toString().toFloat()
                    val newRotation = fields[4].text.toString().toFloat()
                    require(newName.isNotBlank() && newName.length <= 64) {
                        "Имя должно содержать от 1 до 64 символов"
                    }
                    require(listOf(newX, newY, newZ, newScale, newRotation).all { it.isFinite() }) {
                        "Введи обычные конечные числа"
                    }
                    require(listOf(newX, newY, newZ).all { it in -1000f..1000f }) {
                        "Координаты должны быть в диапазоне от -1000 до 1000"
                    }
                    require(newScale in 0.1f..10f) { "Масштаб должен быть от 0.1 до 10" }
                    item.name = newName
                    item.x = newX
                    item.y = newY
                    item.z = newZ
                    item.scale = newScale
                    item.rotation = newRotation
                    if (!persistSceneMutation(previousObjects, previousSelection)) return@setPositiveButton
                    showScene()
                } catch (error: Exception) {
                    Toast.makeText(this, error.message ?: "Проверь введённые значения", Toast.LENGTH_LONG).show()
                }
            }
            .show()
    }

    private fun showCode() {
        resetScreen("CODE EDITOR")
        openCodeEditor = null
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
        openCodeEditor = editor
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
                setOnLongClickListener {
                    showProjectActions(file)
                    true
                }
            }
            val details = LinearLayout(this).apply {
                orientation = LinearLayout.VERTICAL
                gravity = Gravity.CENTER_VERTICAL
            }
            details.addView(TextView(this).apply {
                text = file.nameWithoutExtension
                textSize = 13f
                maxLines = 1
                ellipsize = android.text.TextUtils.TruncateAt.END
                setTextColor(textMain)
            })
            details.addView(TextView(this).apply {
                val kb = (file.length() / 1024f)
                text = String.format(Locale.ROOT, "%.1f KB  •  %s", kb, if (file.canWrite()) "локальный проект" else "только чтение")
                textSize = 10f
                setTextColor(textMuted)
            })
            row.addView(details, LinearLayout.LayoutParams(0, dp(44), 1f))
            row.addView(actionButton("Открыть") {
                if (loadProject(file)) showHome()
            })
            row.addView(actionButton("⋮") { showProjectActions(file) })
            list.addView(row, LinearLayout.LayoutParams(-1, dp(64)).apply {
                setMargins(0, dp(6), 0, 0)
            })
        }
        val scroll = ScrollView(this).apply { addView(list) }
        content.addView(scroll, LinearLayout.LayoutParams(-1, 0, 1f))
        content.addView(actionButton("Экспортировать текущий проект") { shareProject() })
    }

    private fun showProjectActions(file: File) {
        if (!file.exists()) {
            Toast.makeText(this, "Файл проекта уже отсутствует", Toast.LENGTH_SHORT).show()
            showFiles()
            return
        }
        AlertDialog.Builder(this)
            .setTitle(file.nameWithoutExtension)
            .setItems(arrayOf("Открыть проект", "Переименовать", "Удалить")) { _, choice ->
                when (choice) {
                    0 -> {
                        if (loadProject(file)) showHome()
                    }
                    1 -> renameProjectFile(file)
                    2 -> confirmDeleteProject(file)
                }
            }
            .show()
    }

    private fun renameProjectFile(file: File) {
        val input = EditText(this).apply {
            setText(file.nameWithoutExtension)
            setSingleLine(true)
            hint = "Название проекта"
        }
        AlertDialog.Builder(this)
            .setTitle("Переименовать проект")
            .setView(input)
            .setNegativeButton("Отмена", null)
            .setPositiveButton("Сохранить") { _, _ ->
                var temp: File? = null
                var backup: File? = null
                try {
                    require(file.isFile && file.length() in 1L..MAX_PROJECT_FILE_BYTES) {
                        "Файл проекта отсутствует или превышает 2 МБ"
                    }
                    val newName = input.text.toString().trim()
                    require(newName.isNotBlank()) { "Название не может быть пустым" }
                    require(newName.length <= 64) { "Максимум 64 символа" }
                    val currentFile = findProjectFile(project.name)?.canonicalFile
                    val source = file.canonicalFile
                    val isCurrentProject = currentFile == source
                    val target = fileFor(newName).canonicalFile
                    val sameFile = target == source
                    require(sameFile || !target.exists()) {
                        "Проект с таким именем уже существует"
                    }

                    val json = JSONObject(file.readText(Charsets.UTF_8))
                    require(json.optString("schema") == "pc-game-studio/project-v1") {
                        "Файл не является проектом PC Game Studio"
                    }
                    json.put("name", newName)
                    val tempFile = File(projectsDirectory(), "${target.name}.${UUID.randomUUID()}.tmp")
                    temp = tempFile
                    tempFile.writeText(json.toString(2), Charsets.UTF_8)
                    require(tempFile.length() in 1L..MAX_PROJECT_FILE_BYTES) {
                        "Новый файл проекта имеет недопустимый размер"
                    }

                    if (sameFile) {
                        val backupFile = File(projectsDirectory(), "${target.name}.${UUID.randomUUID()}.backup")
                        backup = backupFile
                        require(file.renameTo(backupFile)) {
                            "Не удалось создать резервную копию перед переименованием"
                        }
                        if (!tempFile.renameTo(target)) {
                            backupFile.renameTo(file)
                            throw IllegalStateException("Не удалось записать переименованный проект")
                        }
                        backup.delete()
                        backup = null
                    } else {
                        require(tempFile.renameTo(target)) {
                            "Не удалось записать новый файл проекта"
                        }
                        if (!file.delete()) {
                            target.delete()
                            throw IllegalStateException("Не удалось удалить старый файл")
                        }
                    }
                    temp = null

                    if (isCurrentProject) {
                        project.name = newName
                        getSharedPreferences("pc-game-studio", MODE_PRIVATE).edit()
                            .putString("last_project", newName).apply()
                        if (::startMenuProjectLabel.isInitialized) startMenuProjectLabel.text = newName
                    }
                    Toast.makeText(this, "Проект переименован", Toast.LENGTH_SHORT).show()
                    showFiles()
                } catch (error: Exception) {
                    Toast.makeText(this, "Ошибка переименования: ${error.message}", Toast.LENGTH_LONG).show()
                } finally {
                    temp?.takeIf { it.exists() }?.delete()
                    backup?.takeIf { it.exists() }?.let { saved ->
                        if (!file.exists()) saved.renameTo(file) else saved.delete()
                    }
                }
            }
            .show()
    }

    private fun confirmDeleteProject(file: File) {
        AlertDialog.Builder(this)
            .setTitle("Удалить проект?")
            .setMessage("Файл «${file.nameWithoutExtension}» будет удалён с телефона. Это действие нельзя отменить.")
            .setNegativeButton("Отмена", null)
            .setPositiveButton("Удалить") { _, _ ->
                try {
                    val isCurrentProject = findProjectFile(project.name)?.canonicalFile == file.canonicalFile
                    require(file.delete()) { "Не удалось удалить файл" }
                    if (isCurrentProject) {
                        getSharedPreferences("pc-game-studio", MODE_PRIVATE).edit()
                            .remove("last_project").apply()
                        // Switch away from the deleted in-memory project so a later autosave
                        // cannot silently recreate the file the user just removed.
                        var replacementName = "Untitled Project"
                        var suffix = 2
                        while ((findProjectFile(replacementName) ?: fileFor(replacementName)).exists()) {
                            replacementName = "Untitled Project $suffix"
                            suffix++
                        }
                        createProjectNamed(replacementName)
                    }
                    Toast.makeText(this, "Проект удалён", Toast.LENGTH_SHORT).show()
                    showFiles()
                } catch (error: Exception) {
                    Toast.makeText(this, "Ошибка удаления: ${error.message}", Toast.LENGTH_LONG).show()
                }
            }
            .show()
    }

    private fun showWindowsPrograms() {
        resetScreen("WINDOWS PROGRAMS")
        content.addView(heading("Windows-программы", 21f))
        content.addView(label(
            "Выбери .EXE-файл из памяти телефона. Приложение сохранит его копию и покажет сведения о файле.",
            13f, textMuted
        ).apply { setPadding(0, dp(4), 0, dp(12)) })

        val fileCard = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(14), dp(12), dp(14), dp(12))
            background = GradientDrawable().apply {
                setColor(Color.rgb(20, 29, 43))
                cornerRadius = dp(12).toFloat()
                setStroke(dp(1), Color.rgb(54, 75, 101))
            }
        }
        fileCard.addView(label("ВЫБРАННЫЙ ФАЙЛ", 10f, accent))
        fileCard.addView(TextView(this).apply {
            text = if (selectedExeName.isBlank()) "Файл ещё не выбран" else selectedExeName
            textSize = 15f
            setTextColor(textMain)
            setPadding(0, dp(8), 0, dp(4))
        })
        val exeInfo = selectedExeFile?.let { inspectWindowsExe(it) }
        val fileDescription = if (selectedExeFile?.isFile == true) {
            "Размер: ${formatFileSize(selectedExeFile!!.length())}\nТип: ${exeInfo ?: "Неизвестный формат PE"}"
        } else {
            "Выбери EXE-файл. Проверим сигнатуру и архитектуру перед импортом."
        }
        fileCard.addView(label(fileDescription, 11f, textMuted).apply {
            setPadding(0, dp(4), 0, 0)
        })
        content.addView(fileCard, LinearLayout.LayoutParams(-1, -2).apply {
            setMargins(0, dp(8), 0, dp(12))
        })

        content.addView(actionButton("Выбрать EXE-файл") { chooseExeFile() })
        content.addView(actionButton("Попробовать открыть EXE") { tryOpenExe() })
        content.addView(actionButton("Очистить выбранный файл") {
            selectedExeUri = null
            selectedExeFile = null
            selectedExeName = ""
            getSharedPreferences("pc-game-studio", MODE_PRIVATE).edit()
                .remove("last_exe_uri").remove("last_exe_name").remove("last_exe_path").apply()
            showWindowsPrograms()
        })
        content.addView(label(
            "Важно: Android не запускает Windows EXE напрямую. Сейчас можно выбрать и сохранить EXE, а затем попробовать передать его установленному совместимому приложению. Для полноценного запуска Windows-программ потребуется отдельная среда совместимости (например, Wine и слой эмуляции x86); она ещё не встроена.",
            12f, textMuted
        ).apply { setPadding(0, dp(16), 0, 0) })
    }

    private fun chooseExeFile() {
        val intent = Intent(Intent.ACTION_OPEN_DOCUMENT).apply {
            addCategory(Intent.CATEGORY_OPENABLE)
            type = "*/*"
            putExtra(Intent.EXTRA_MIME_TYPES, arrayOf(
                "application/x-msdownload",
                "application/vnd.microsoft.portable-executable",
                "application/octet-stream"
            ))
        }
        try {
            startActivityForResult(intent, REQUEST_EXE_FILE)
        } catch (error: Exception) {
            Toast.makeText(this, "Не удалось открыть выбор файлов: ${error.message}", Toast.LENGTH_LONG).show()
        }
    }

    @Deprecated("The document picker result is handled for broad Android compatibility")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode != REQUEST_EXE_FILE || resultCode != RESULT_OK) return
        val uri = data?.data ?: return
        val name = queryDisplayName(uri) ?: "selected-program.exe"
        if (!name.lowercase(Locale.ROOT).endsWith(".exe")) {
            Toast.makeText(this, "Выбери файл с расширением .exe", Toast.LENGTH_LONG).show()
            return
        }
        try {
            val flags = data.flags and (Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_GRANT_WRITE_URI_PERMISSION)
            if (flags != 0) runCatching { contentResolver.takePersistableUriPermission(uri, flags) }
            val directory = File(filesDir, "windows-programs").apply { mkdirs() }
            val safeName = name.replace(Regex("[^\\p{L}\\p{N}._ -]"), "_").take(100)
            val targetName = if (File(directory, safeName).exists()) {
                "${File(safeName).nameWithoutExtension}-${System.currentTimeMillis()}.${File(safeName).extension}"
            } else safeName
            val target = File(directory, targetName)
            val temporary = File(directory, "$targetName.importing")
            try {
                contentResolver.openInputStream(uri)?.use { input ->
                    temporary.outputStream().buffered().use { output ->
                        val buffer = ByteArray(64 * 1024)
                        var total = 0L
                        while (true) {
                            val count = input.read(buffer)
                            if (count < 0) break
                            total += count
                            if (total > MAX_EXE_BYTES) throw IllegalArgumentException("Файл больше 512 МБ")
                            output.write(buffer, 0, count)
                        }
                    }
                } ?: throw IllegalStateException("Не удалось прочитать файл")
                val architecture = inspectWindowsExe(temporary)
                    ?: throw IllegalArgumentException("Файл имеет расширение .exe, но не распознан как Windows PE-программа")
                if (!temporary.renameTo(target)) throw IllegalStateException("Не удалось сохранить EXE")
                selectedExeUri = uri
                selectedExeFile = target
                selectedExeName = name
                getSharedPreferences("pc-game-studio", MODE_PRIVATE).edit()
                    .putString("last_exe_uri", uri.toString())
                    .putString("last_exe_name", name)
                    .putString("last_exe_path", target.absolutePath)
                    .apply()
                Toast.makeText(this, "Импортировано: $architecture", Toast.LENGTH_SHORT).show()
                showWindowsPrograms()
            } finally {
                if (temporary.exists()) temporary.delete()
            }
        } catch (error: Exception) {
            Toast.makeText(this, "Ошибка импорта EXE: ${error.message}", Toast.LENGTH_LONG).show()
        }
    }

    private fun inspectWindowsExe(file: File): String? {
        return try {
            RandomAccessFile(file, "r").use { input ->
                if (input.length() < 64L || input.readUnsignedByte() != 0x4D ||
                    input.readUnsignedByte() != 0x5A) return null
                input.seek(0x3C)
                val peOffset = Integer.reverseBytes(input.readInt()).toLong() and 0xFFFFFFFFL
                if (peOffset < 64L || peOffset + 6L > input.length()) return null
                input.seek(peOffset)
                if (input.readUnsignedByte() != 0x50 || input.readUnsignedByte() != 0x45 ||
                    input.readUnsignedByte() != 0 || input.readUnsignedByte() != 0) return null
                val machine = java.lang.Short.reverseBytes(input.readShort()).toInt() and 0xFFFF
                when (machine) {
                    0x014C -> "Windows x86 · 32-bit"
                    0x8664 -> "Windows x64 · 64-bit"
                    0xAA64 -> "Windows ARM64"
                    0x01C0, 0x01C4 -> "Windows ARM · 32-bit"
                    else -> "Windows PE · архитектура 0x${machine.toString(16)}"
                }
            }
        } catch (_: Exception) {
            null
        }
    }

    private fun formatFileSize(bytes: Long): String {
        if (bytes < 1024L) return "$bytes Б"
        if (bytes < 1024L * 1024L) return String.format(Locale.ROOT, "%.1f КБ", bytes / 1024.0)
        return String.format(Locale.ROOT, "%.1f МБ", bytes / (1024.0 * 1024.0))
    }

    private fun queryDisplayName(uri: android.net.Uri): String? {
        var cursor: Cursor? = null
        return try {
            cursor = contentResolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME), null, null, null)
            if (cursor != null && cursor.moveToFirst()) {
                val index = cursor.getColumnIndex(OpenableColumns.DISPLAY_NAME)
                if (index >= 0) cursor.getString(index) else null
            } else null
        } catch (_: Exception) {
            null
        } finally {
            cursor?.close()
        }
    }

    private fun tryOpenExe() {
        val uri = selectedExeUri
        if (uri == null) {
            Toast.makeText(this, "Сначала выбери EXE-файл", Toast.LENGTH_SHORT).show()
            return
        }
        val intent = Intent(Intent.ACTION_VIEW).apply {
            setDataAndType(uri, "application/octet-stream")
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        }
        try {
            if (intent.resolveActivity(packageManager) != null) {
                startActivity(Intent.createChooser(intent, "Открыть EXE совместимым приложением"))
            } else {
                AlertDialog.Builder(this)
                    .setTitle("Среда запуска не найдена")
                    .setMessage("Файл «$selectedExeName» сохранён, но на Android нет встроенного запуска Windows EXE. Для выполнения нужна установленная и настроенная среда совместимости. Сам PC Game Studio пока не содержит Wine/эмулятор Windows.")
                    .setPositiveButton("Понятно", null)
                    .show()
            }
        } catch (error: Exception) {
            Toast.makeText(this, "Не удалось передать EXE приложению: ${error.message}", Toast.LENGTH_LONG).show()
        }
    }

    companion object {
        private const val REQUEST_EXE_FILE = 4107
        private const val MAX_EXE_BYTES = 512L * 1024L * 1024L
        private const val MAX_SCRIPT_CHARS = 1_000_000
        private const val MAX_SCENE_OBJECTS = 300
        private const val MAX_PROJECT_FILE_BYTES = 2L * 1024L * 1024L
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

    private fun recoverProjectBackups() {
        val directory = projectsDirectory()
        directory.listFiles()?.filter { it.isFile && it.name.endsWith(".json.backup") }?.forEach { backup ->
            val target = File(directory, backup.name.removeSuffix(".backup"))
            val targetIsValid = runCatching {
                target.isFile && target.length() in 1L..MAX_PROJECT_FILE_BYTES &&
                    JSONObject(target.readText(Charsets.UTF_8))
                        .optString("schema") == "pc-game-studio/project-v1"
            }.getOrDefault(false)
            if (!targetIsValid && backup.isFile && backup.length() in 1L..MAX_PROJECT_FILE_BYTES) {
                if (target.exists()) target.delete()
                if (!backup.renameTo(target)) {
                    Toast.makeText(this, "Не удалось восстановить резервную копию ${target.name}", Toast.LENGTH_LONG).show()
                }
            } else {
                backup.delete()
            }
        }
    }

    private fun fileFor(name: String): File {
        // Keep Cyrillic and other Unicode letters so the path is stable across launches.
        val slug = name.lowercase(Locale.ROOT)
            .replace(Regex("[^\\p{L}\\p{N}_-]+"), "-")
            .trim('-')
            .ifBlank { "project" }
        return File(projectsDirectory(), "$slug.json")
    }

    private fun findProjectFile(name: String): File? {
        fun matchesProject(candidate: File): Boolean = runCatching {
            candidate.isFile && candidate.length() in 1L..MAX_PROJECT_FILE_BYTES &&
                JSONObject(candidate.readText(Charsets.UTF_8)).let { json ->
                    json.optString("schema") == "pc-game-studio/project-v1" &&
                        json.optString("name") == name
                }
        }.getOrDefault(false)

        val direct = fileFor(name)
        if (matchesProject(direct)) return direct

        // If a direct-path file is damaged, still allow recovery from a valid legacy copy.
        return projectsDirectory().listFiles()
            ?.asSequence()
            ?.filter { it.isFile && it.extension == "json" && it != direct }
            ?.firstOrNull(::matchesProject)
    }

    private fun saveProject(showToast: Boolean = true): Boolean {
        return try {
            require(project.name.isNotBlank() && project.name.length <= 64) { "Название проекта должно содержать от 1 до 64 символов" }
            require(project.script.length <= MAX_SCRIPT_CHARS) { "Скрипт проекта превышает 1 МБ" }
            require(project.objects.size <= MAX_SCENE_OBJECTS) { "В сцене превышен лимит объектов" }
            require(project.objects.map { it.id }.toSet().size == project.objects.size) { "В сцене обнаружены повторяющиеся ID объектов" }
            project.objects.forEachIndexed { index, item ->
                require(item.id.isNotBlank() && item.id.length <= 128) { "Некорректный ID объекта ${index + 1}" }
                require(item.name.isNotBlank() && item.name.length <= 64) { "Некорректное имя объекта ${index + 1}" }
                require(item.type in setOf("Cube", "Sphere", "Plane", "Light", "Camera")) { "Неизвестный тип объекта ${index + 1}" }
                require(item.material in 0..4) { "Некорректный материал объекта ${index + 1}" }
                require(listOf(item.x, item.y, item.z, item.scale, item.rotation).all { it.isFinite() }) { "Некорректные числовые данные объекта ${index + 1}" }
                require(listOf(item.x, item.y, item.z).all { it in -1000f..1000f }) { "Координаты объекта ${index + 1} вне диапазона" }
                require(item.scale in 0.1f..10f) { "Масштаб объекта ${index + 1} вне диапазона" }
            }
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
            val serialized = rootJson.toString(2)
            require(serialized.toByteArray(Charsets.UTF_8).size in 1..MAX_PROJECT_FILE_BYTES.toInt()) {
                "Размер проекта превышает 2 МБ"
            }
            val target = fileFor(project.name)
            val temp = File(projectsDirectory(), "${target.name}.${UUID.randomUUID()}.tmp")
            val backup = File(projectsDirectory(), "${target.name}.backup")
            try {
                temp.writeText(serialized, Charsets.UTF_8)
                if (backup.exists()) {
                    if (!target.exists()) {
                        if (!backup.renameTo(target)) {
                            throw IllegalStateException("Не удалось восстановить резервную копию проекта")
                        }
                    } else if (!backup.delete()) {
                        throw IllegalStateException("Не удалось очистить резервный файл")
                    }
                }
                if (target.exists() && !target.renameTo(backup)) {
                    throw IllegalStateException("Не удалось подготовить предыдущую версию проекта")
                }
                if (!temp.renameTo(target)) {
                    if (backup.exists()) backup.renameTo(target)
                    throw IllegalStateException("Не удалось завершить сохранение проекта")
                }
                if (backup.exists()) backup.delete()
            } finally {
                if (temp.exists()) temp.delete()
            }
            getSharedPreferences("pc-game-studio", MODE_PRIVATE).edit()
                .putString("last_project", project.name).apply()
            if (showToast) {
                Toast.makeText(this, "Проект сохранён на телефоне", Toast.LENGTH_SHORT).show()
            }
            true
        } catch (error: Exception) {
            if (showToast) {
                Toast.makeText(this, "Ошибка сохранения: ${error.message}", Toast.LENGTH_LONG).show()
            }
            false
        }
    }

    // Never migrate or remove a legacy file unless parsing and the replacement save both succeed.
    private fun loadLastProject() {
        val name = getSharedPreferences("pc-game-studio", MODE_PRIVATE).getString("last_project", null) ?: return
        val file = findProjectFile(name) ?: return
        if (!loadProject(file)) return
        val stableFile = fileFor(project.name)
        if (file.canonicalFile != stableFile.canonicalFile) {
            if (saveProject(showToast = false)) file.delete()
        }
    }

    private fun loadProject(file: File): Boolean {
        return try {
            require(file.isFile && file.length() in 1L..MAX_PROJECT_FILE_BYTES) { "Размер файла проекта недопустим (максимум 2 МБ)" }
            val json = JSONObject(file.readText(Charsets.UTF_8))
            require(json.optString("schema") == "pc-game-studio/project-v1") { "Неподдерживаемый формат проекта" }
            val loadedName = json.optString("name", file.nameWithoutExtension).trim()
            require(loadedName.isNotBlank() && loadedName.length <= 64) {
                "Некорректное название проекта"
            }
            require(!json.has("script") || json.opt("script") is String) {
                "Некорректный формат скрипта проекта"
            }
            val loadedScript = json.optString("script", StudioProject.DEFAULT_SCRIPT)
            require(loadedScript.length <= MAX_SCRIPT_CHARS) { "Скрипт проекта превышает 1 МБ" }
            val loaded = StudioProject(name = loadedName, script = loadedScript)
            require(json.has("objects") && json.optJSONArray("objects") != null) {
                "В файле отсутствует корректный список объектов; проект не загружен, чтобы не потерять данные"
            }
            val array = json.getJSONArray("objects")
            require(array.length() <= MAX_SCENE_OBJECTS) { "В проекте слишком много объектов" }
            val usedIds = mutableSetOf<String>()
            for (i in 0 until array.length()) {
                val item = array.getJSONObject(i)
                fun finiteNumber(key: String, default: Double): Float {
                    require(!item.has(key) || item.opt(key) is Number) {
                        "Поле $key объекта ${i + 1} должно быть числом"
                    }
                    val value = item.optDouble(key, default)
                    require(value.isFinite()) { "Некорректное значение $key у объекта ${i + 1}" }
                    val result = value.toFloat()
                    require(result.isFinite()) { "Слишком большое значение $key у объекта ${i + 1}" }
                    return result
                }
                val x = finiteNumber("x", 0.0)
                val y = finiteNumber("y", 0.0)
                val z = finiteNumber("z", 0.0)
                val scale = finiteNumber("scale", 1.0)
                val rotation = finiteNumber("rotation", 0.0)
                require(listOf(x, y, z).all { it in -1000f..1000f }) {
                    "Координаты объекта ${i + 1} вне допустимого диапазона"
                }
                require(scale in 0.1f..10f) { "Некорректный масштаб объекта ${i + 1}" }
                require(!item.has("id") || item.opt("id") is String) {
                    "Некорректный ID объекта ${i + 1}"
                }
                val rawId = item.optString("id", "")
                val id = rawId.takeIf { it.isNotBlank() && it.length <= 128 && usedIds.add(it) }
                    ?: UUID.randomUUID().toString().also { usedIds.add(it) }
                require(!item.has("type") || item.opt("type") is String) {
                    "Некорректный тип объекта ${i + 1}"
                }
                val rawType = item.optString("type", "Cube")
                require(rawType in setOf("Cube", "Sphere", "Plane", "Light", "Camera")) {
                    "Неизвестный тип объекта ${i + 1}"
                }
                require(!item.has("material") || item.opt("material") is Number) {
                    "Материал объекта ${i + 1} должен быть числом"
                }
                val materialValue = item.optDouble("material", 0.0)
                require(materialValue.isFinite() && materialValue % 1.0 == 0.0) {
                    "Некорректный материал объекта ${i + 1}"
                }
                val material = materialValue.toInt()
                require(material in 0..4) { "Некорректный материал объекта ${i + 1}" }
                require(!item.has("name") || item.opt("name") is String) {
                    "Имя объекта ${i + 1} должно быть текстом"
                }
                val loadedObjectName = item.optString("name", "Object ${i + 1}").take(64).ifBlank { "Object ${i + 1}" }
                loaded.objects.add(SceneObject(
                    id = id,
                    name = loadedObjectName,
                    type = rawType,
                    x = x,
                    y = y,
                    z = z,
                    scale = scale,
                    rotation = rotation,
                    material = material
                ))
            }
            project = loaded
            selectedIndex = project.objects.lastIndex
            undoHistory.clear()
            redoHistory.clear()
            getSharedPreferences("pc-game-studio", MODE_PRIVATE).edit()
                .putString("last_project", project.name).apply()
            if (::startMenuProjectLabel.isInitialized) startMenuProjectLabel.text = project.name
            Toast.makeText(this, "Открыт проект: ${project.name}", Toast.LENGTH_SHORT).show()
            true
        } catch (error: Exception) {
            Toast.makeText(this, "Не удалось открыть проект: ${error.message}", Toast.LENGTH_LONG).show()
            false
        }
    }

    private fun shareProject() {
        try {
            saveOpenCodeEditor()
            require(saveProject(showToast = false)) { "Не удалось сохранить проект перед экспортом" }
            val file = fileFor(project.name)
            require(file.isFile && file.length() in 1L..MAX_PROJECT_FILE_BYTES) {
                "Файл проекта для экспорта отсутствует или имеет недопустимый размер"
            }
            val projectJson = file.readText(Charsets.UTF_8)
            val share = Intent(Intent.ACTION_SEND).apply {
                // EXTRA_TEXT must use text/plain for broad Android Sharesheet compatibility.
                type = "text/plain"
                putExtra(Intent.EXTRA_SUBJECT, "PC Game Studio — ${project.name}")
                putExtra(Intent.EXTRA_TEXT, projectJson)
            }
            startActivity(Intent.createChooser(share, "Экспорт проекта"))
        } catch (error: Exception) {
            Toast.makeText(this, "Не удалось экспортировать проект: ${error.message}", Toast.LENGTH_LONG).show()
        }
    }
}

private class DesktopWallpaperView(context: Context) : View(context) {
    private val paint = Paint(Paint.ANTI_ALIAS_FLAG)
    private val glowPaint = Paint(Paint.ANTI_ALIAS_FLAG)

    override fun onDraw(canvas: Canvas) {
        super.onDraw(canvas)
        val w = width.toFloat()
        val h = height.toFloat()
        paint.shader = LinearGradient(
            0f, 0f, w, h,
            intArrayOf(
                Color.rgb(8, 24, 48),
                Color.rgb(15, 75, 112),
                Color.rgb(23, 39, 82)
            ),
            null,
            Shader.TileMode.CLAMP
        )
        canvas.drawRect(0f, 0f, w, h, paint)
        paint.shader = null

        glowPaint.shader = android.graphics.RadialGradient(
            w * 0.76f, h * 0.38f, w * 0.55f,
            intArrayOf(Color.argb(100, 56, 167, 224), Color.argb(0, 27, 77, 132)),
            null,
            Shader.TileMode.CLAMP
        )
        canvas.drawCircle(w * 0.76f, h * 0.38f, w * 0.55f, glowPaint)
        glowPaint.shader = null

        paint.color = Color.argb(28, 180, 225, 255)
        paint.style = Paint.Style.STROKE
        paint.strokeWidth = 2f
        val wave = Path().apply {
            moveTo(w * 0.34f, h * 1.06f)
            cubicTo(w * 0.48f, h * 0.28f, w * 0.82f, h * 0.12f, w * 1.08f, h * 0.48f)
        }
        canvas.drawPath(wave, paint)
        paint.style = Paint.Style.FILL

        paint.color = Color.argb(125, 232, 244, 255)
        paint.textSize = 12f * resources.displayMetrics.density
        paint.typeface = Typeface.create("sans-serif-medium", Typeface.NORMAL)
        canvas.drawText("CREATE  •  BUILD  •  PLAY", w * 0.69f, h * 0.88f, paint)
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
    private var zoom = 1f
    // Screen-space pan keeps vertical drags useful instead of accidentally selecting objects.
    private var panX = 0f
    private var panY = 0f
    private var downX = 0f
    private var downY = 0f
    private var moved = false
    private var lastTapTime = 0L
    private var lastTapX = 0f
    private var lastTapY = 0f
    private val scaleDetector = ScaleGestureDetector(context,
        object : ScaleGestureDetector.SimpleOnScaleGestureListener() {
            override fun onScale(detector: ScaleGestureDetector): Boolean {
                zoom = (zoom * detector.scaleFactor).coerceIn(0.55f, 2.4f)
                invalidate()
                return true
            }
        })

    private fun dp(value: Float): Float = value * resources.displayMetrics.density

    private fun point(x: Float, y: Float, z: Float): PointF {
        val c = cos(orbit)
        val s = sin(orbit)
        val rx = x * c - z * s
        val rz = x * s + z * c
        return PointF(
            width / 2f + (rx - rz) * dp(34f) * zoom + panX,
            height * 0.56f + ((rx + rz) * dp(17f) - y * dp(52f)) * zoom + panY
        )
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
        canvas.drawText("3D SCENE  •  ${items.size} OBJECTS  •  ${(zoom * 100).toInt()}%", dp(10f), dp(20f), text)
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
        // Apply the stored inspector rotation to the visible object geometry.
        // Keep the selection outline and label upright for readability.
        canvas.save()
        canvas.rotate(item.rotation, p.x, p.y - size * 0.65f)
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
        // Lightweight material cues make each stored material visibly distinct in the viewport.
        val left = p.x - size * 0.9f
        val top = p.y - size * 1.55f
        val right = p.x + size * 0.9f
        val bottom = p.y + size * 0.25f
        when (item.material) {
            1 -> {
                stroke.color = Color.argb(190, 185, 238, 255)
                stroke.strokeWidth = dp(2f)
                canvas.drawRoundRect(left, top, right, bottom, dp(7f), dp(7f), stroke)
                fill.color = Color.argb(45, 205, 245, 255)
                canvas.drawCircle(p.x - size * 0.28f, top + size * 0.35f, size * 0.12f, fill)
            }
            2 -> {
                stroke.color = Color.rgb(170, 230, 150)
                stroke.strokeWidth = dp(1.5f)
                for (i in -1..1) {
                    val x = p.x + i * size * 0.42f
                    canvas.drawLine(x, bottom - size * 0.1f, x + size * 0.16f, top + size * 0.35f, stroke)
                }
            }
            3 -> {
                stroke.color = Color.argb(210, 221, 155, 255)
                stroke.strokeWidth = dp(3f)
                canvas.drawCircle(p.x, p.y - size * 0.68f, size * 1.12f, stroke)
                stroke.color = Color.argb(100, 221, 155, 255)
                stroke.strokeWidth = dp(5f)
                canvas.drawCircle(p.x, p.y - size * 0.68f, size * 1.2f, stroke)
            }
            4 -> {
                stroke.color = Color.argb(210, 255, 231, 173)
                stroke.strokeWidth = dp(2f)
                canvas.drawLine(left + size * 0.25f, top + size * 0.2f,
                    right - size * 0.15f, top + size * 0.55f, stroke)
            }
        }
        stroke.style = Paint.Style.STROKE
        canvas.restore()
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
        scaleDetector.onTouchEvent(event)
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                downX = event.x
                downY = event.y
                moved = false
                return true
            }
            MotionEvent.ACTION_POINTER_DOWN -> {
                moved = true
                return true
            }
            MotionEvent.ACTION_MOVE -> {
                if (event.pointerCount > 1 || scaleDetector.isInProgress) {
                    moved = true
                    return true
                }
                val dx = event.x - downX
                val dy = event.y - downY
                if (kotlin.math.hypot(dx.toDouble(), dy.toDouble()) > dp(3f)) moved = true
                if (moved) {
                    // Horizontal drag orbits the scene; vertical drag pans the viewport.
                    orbit += dx / width.coerceAtLeast(1) * 2.4f
                    panX += dx * 0.35f
                    panY += dy
                    downX = event.x
                    downY = event.y
                    invalidate()
                }
                return true
            }
            MotionEvent.ACTION_UP -> {
                if (!moved) {
                    val now = SystemClock.uptimeMillis()
                    val isDoubleTap = now - lastTapTime in 1L..320L &&
                        kotlin.math.hypot((event.x - lastTapX).toDouble(), (event.y - lastTapY).toDouble()) < dp(32f)
                    if (isDoubleTap) {
                        orbit = 0.55f
                        zoom = 1f
                        panX = 0f
                        panY = 0f
                        lastTapTime = 0L
                        invalidate()
                    } else {
                        val nearest = objects().mapIndexed { index, item ->
                            val p = point(item.x, item.y, item.z)
                            val objectSize = dp(23f * item.scale.coerceIn(0.2f, 4f))
                            val visualCenterY = p.y - objectSize * 0.8f
                            val distance = kotlin.math.hypot(
                                (p.x - event.x).toDouble(),
                                (visualCenterY - event.y).toDouble()
                            )
                            val hitRadius = maxOf(dp(30f), objectSize * 1.45f)
                            index to (distance / hitRadius)
                        }.minByOrNull { it.second }
                        if (nearest != null && nearest.second < 1f) onSelect(nearest.first)
                        lastTapTime = now
                        lastTapX = event.x
                        lastTapY = event.y
                    }
                }
                performClick()
                return true
            }
            MotionEvent.ACTION_CANCEL, MotionEvent.ACTION_POINTER_UP -> {
                moved = true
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
