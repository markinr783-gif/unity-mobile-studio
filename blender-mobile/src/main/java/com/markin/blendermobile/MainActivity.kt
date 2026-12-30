package com.markin.blendermobile

import android.app.Activity
import android.app.AlertDialog
import android.content.Intent
import android.graphics.Color
import android.opengl.GLES20
import android.opengl.GLSurfaceView
import android.opengl.Matrix
import android.text.InputType
import android.os.Bundle
import android.view.Gravity
import android.view.MotionEvent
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
import kotlin.math.cos
import kotlin.math.sin

class MainActivity : Activity() {
    private lateinit var title: TextView
    private lateinit var viewport: GLSurfaceView
    private lateinit var renderer: BlenderRenderer
    private var pendingExport = ""
    private var vertexMoveEnabled = false
    private var faceSelectEnabled = false
    private var edgeSelectEnabled = false
    private val exportRequest = 41

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = Color.rgb(24, 26, 30)
        window.navigationBarColor = Color.rgb(24, 26, 30)
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(30, 32, 37))
        }
        title = TextView(this).apply {
            text = "BLENDER MOBILE  /  MODEL WORKSPACE"
            setTextColor(Color.WHITE)
            textSize = 15f
            setPadding(14, 12, 12, 12)
        }
        root.addView(title)

        renderer = BlenderRenderer()
        getSharedPreferences("blendermobile", MODE_PRIVATE).getString("scene", null)?.let { savedScene ->
            try {
                renderer.load(savedScene)
            } catch (error: Exception) {
                Toast.makeText(
                    this,
                    error.message ?: "Не удалось открыть сохранённый проект",
                    Toast.LENGTH_LONG
                ).show()
            }
        }
        viewport = GLSurfaceView(this).apply {
            setEGLContextClientVersion(2)
            setRenderer(renderer)
            renderMode = GLSurfaceView.RENDERMODE_CONTINUOUSLY
            setOnTouchListener { _, event ->
                when (event.action) {
                    MotionEvent.ACTION_DOWN -> { renderer.touch(event.x, event.y, true); true }
                    MotionEvent.ACTION_MOVE -> { renderer.touch(event.x, event.y, false); true }
                    MotionEvent.ACTION_UP -> {
                        if (faceSelectEnabled) {
                            val face = renderer.pickFace(event.x, event.y)
                            if (face >= 0) title.text = "BLENDER MOBILE  /  FACE $face SELECTED  /  " + renderer.sceneSummary()
                        } else if (edgeSelectEnabled) {
                            val edge = renderer.pickEdge(event.x, event.y)
                            if (edge >= 0) title.text = "BLENDER MOBILE  /  EDGE $edge SELECTED  /  " + renderer.sceneSummary()
                        } else {
                            val vertex = renderer.pickVertex(event.x, event.y)
                            if (vertex >= 0) title.text = "BLENDER MOBILE  /  VERTEX $vertex SELECTED  /  " + renderer.sceneSummary()
                        }
                        true
                    }
                    else -> true
                }
            }
        }
        root.addView(viewport, LinearLayout.LayoutParams(-1, 0, 1f))

        val strip = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
        }
        val scroll = HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            addView(strip)
        }
        fun tool(label: String, action: () -> Unit) {
            strip.addView(Button(this).apply {
                text = label
                isAllCaps = false
                setOnClickListener {
                    try {
                        action()
                    } catch (error: Exception) {
                        Toast.makeText(this@MainActivity, "Операция не выполнена: " + (error.message ?: "ошибка"), Toast.LENGTH_LONG).show()
                    }
                }
            })
        }
        fun refresh(message: String) {
            title.text = "BLENDER MOBILE  /  " + message + "  /  " + renderer.sceneSummary()
        }
        tool("AI Bridge") { showAiBridge() }
        tool("Bank Props") { renderer.buildBankProps(); refresh("BANK PROPS READY") }
        tool("Add Cube") { renderer.addObject(0); refresh("CUBE ADDED") }
        tool("Add Sphere") { renderer.addObject(1); refresh("SPHERE ADDED") }
        tool("Add Cylinder") { renderer.addObject(2); refresh("CYLINDER ADDED") }
        tool("Add Plane") { renderer.addObject(3); refresh("PLANE ADDED") }
        tool("Select") { renderer.selectNext(); refresh("SELECTED") }
        tool("Edit Vertex") { showVertexDialog() }
        tool("Select Face") {
            faceSelectEnabled = !faceSelectEnabled
            if (faceSelectEnabled) edgeSelectEnabled = false
            renderer.setFaceSelectMode(faceSelectEnabled)
            renderer.setEdgeSelectMode(edgeSelectEnabled)
            refresh(if (faceSelectEnabled) "FACE SELECTION ON" else "FACE SELECTION OFF")
            Toast.makeText(this, if (faceSelectEnabled) "Коснись треугольной грани модели" else "Выбор граней выключен", Toast.LENGTH_SHORT).show()
        }
        tool("Select Edge") {
            edgeSelectEnabled = !edgeSelectEnabled
            if (edgeSelectEnabled) faceSelectEnabled = false
            renderer.setFaceSelectMode(faceSelectEnabled)
            renderer.setEdgeSelectMode(edgeSelectEnabled)
            refresh(if (edgeSelectEnabled) "EDGE SELECTION ON" else "EDGE SELECTION OFF")
            Toast.makeText(this, if (edgeSelectEnabled) "Коснись ребра модели" else "Выбор рёбер выключен", Toast.LENGTH_SHORT).show()
        }
        tool("Move Vertex") {
            vertexMoveEnabled = !vertexMoveEnabled
            renderer.setVertexMoveMode(vertexMoveEnabled)
            refresh(if (vertexMoveEnabled) "VERTEX DRAG ON · SELECTED VERTEX" else "VERTEX DRAG OFF")
            Toast.makeText(this, if (vertexMoveEnabled) "Касайся и перетаскивай выбранную вершину" else "Перемещение вершин выключено", Toast.LENGTH_SHORT).show()
        }
        tool("Move") { showTransformDialog(false) }
        tool("Scale") { showTransformDialog(true) }
        tool("Rotate Object") { showRotationDialog() }
        tool("Duplicate") { renderer.duplicateSelected(); refresh("DUPLICATED") }
        tool("Delete") { renderer.deleteSelected(); refresh("DELETED") }
        tool("Material") { renderer.nextMaterial(); refresh("MATERIAL") }
        tool("Rotate View") { renderer.rotateStep(); refresh("VIEW ROTATED") }
        tool("Save") {
            getSharedPreferences("blendermobile", MODE_PRIVATE).edit()
                .putString("scene", renderer.save()).apply()
            Toast.makeText(this, "Project saved on this phone", Toast.LENGTH_SHORT).show()
            refresh("SAVED")
        }
        tool("Export OBJ") {
            pendingExport = renderer.toObj()
            val intent = Intent(Intent.ACTION_CREATE_DOCUMENT).apply {
                addCategory(Intent.CATEGORY_OPENABLE)
                type = "text/plain"
                putExtra(Intent.EXTRA_TITLE, "blender-mobile-model.obj")
            }
            startActivityForResult(intent, exportRequest)
        }
        root.addView(scroll)
        setContentView(root)
        refresh("READY")
        handleIncomingBridgeIntent(intent)
    }

    private fun showVertexDialog() {
        val editor = EditText(this).apply {
            hint = "Индекс вершины, X,Y,Z — выбранная: ${renderer.selectedVertexIndex()}"
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_NUMBER_FLAG_DECIMAL or InputType.TYPE_NUMBER_FLAG_SIGNED
            setSingleLine(true)
        }
        AlertDialog.Builder(this)
            .setTitle("Редактирование вершины меша")
            .setMessage("Коснись вершины модели в 3D-окне, затем введи индекс и новые локальные координаты X,Y,Z. Вершина подсвечивается красной точкой.")
            .setView(editor)
            .setNegativeButton("Отмена", null)
            .setPositiveButton("Применить") { _, _ ->
                try {
                    val values = editor.text.toString().split(",").map { it.trim().toFloat() }
                    require(values.size == 4) { "Формат: индекс,X,Y,Z" }
                    require(values[0].toInt().toFloat() == values[0]) { "Индекс должен быть целым" }
                    renderer.setSelectedVertex(values[0].toInt(), values[1], values[2], values[3])
                    getSharedPreferences("blendermobile", MODE_PRIVATE).edit()
                        .putString("scene", renderer.save()).apply()
                    title.text = "BLENDER MOBILE  /  VERTEX EDITED  /  " + renderer.sceneSummary()
                } catch (error: Exception) {
                    Toast.makeText(this, "Не удалось изменить вершину: " + error.message, Toast.LENGTH_LONG).show()
                }
            }
            .show()
    }

    private fun showTransformDialog(scale: Boolean) {
        val editor = EditText(this).apply {
            hint = if (scale) "Например: 1.5" else "X,Y,Z — например: 1,0,0"
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_NUMBER_FLAG_DECIMAL or InputType.TYPE_NUMBER_FLAG_SIGNED
            setSingleLine(true)
        }
        AlertDialog.Builder(this)
            .setTitle(if (scale) "Масштаб объекта" else "Смещение объекта (X,Y,Z)")
            .setView(editor)
            .setNegativeButton("Отмена", null)
            .setPositiveButton("Применить") { _, _ ->
                try {
                    if (scale) renderer.setSelectedScale(editor.text.toString().trim().toFloat())
                    else {
                        val values = editor.text.toString().split(",").map { it.trim().toFloat() }
                        require(values.size == 3) { "Введи три числа через запятую" }
                        renderer.moveSelected(values[0], values[1], values[2])
                    }
                    title.text = "BLENDER MOBILE  /  TRANSFORM  /  " + renderer.sceneSummary()
                } catch (error: Exception) {
                    Toast.makeText(this, "Не удалось изменить объект: " + error.message, Toast.LENGTH_LONG).show()
                }
            }
            .show()
    }

    private fun showRotationDialog() {
        val editor = EditText(this).apply {
            hint = "X,Y,Z в градусах — например: 0,45,0"
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_NUMBER_FLAG_DECIMAL or InputType.TYPE_NUMBER_FLAG_SIGNED
            setSingleLine(true)
        }
        AlertDialog.Builder(this)
            .setTitle("Поворот объекта (X,Y,Z)")
            .setView(editor)
            .setNegativeButton("Отмена", null)
            .setPositiveButton("Применить") { _, _ ->
                try {
                    val values = editor.text.toString().split(",").map { it.trim().toFloat() }
                    require(values.size == 3) { "Введи три угла через запятую" }
                    renderer.rotateSelected(values[0], values[1], values[2])
                    title.text = "BLENDER MOBILE  /  ROTATED  /  " + renderer.sceneSummary()
                } catch (error: Exception) {
                    Toast.makeText(this, "Не удалось повернуть объект: " + error.message, Toast.LENGTH_LONG).show()
                }
            }
            .show()
    }

    private fun handleIncomingBridgeIntent(incoming: Intent?) {
        if (incoming?.action != Intent.ACTION_SEND || incoming.type != "text/plain") return
        val script = incoming.getStringExtra(Intent.EXTRA_TEXT)?.trim() ?: return
        if (!script.startsWith("{")) return
        try {
            val message = renderer.executeCommands(script)
            getSharedPreferences("blendermobile", MODE_PRIVATE).edit()
                .putString("scene", renderer.save()).apply()
            title.text = "BLENDER MOBILE  /  SHARED AI: $message"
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
            setText("{\"version\":1,\"commands\":[{\"op\":\"add\",\"type\":\"cube\"},{\"op\":\"move_selected\",\"x\":1.0,\"y\":0.0,\"z\":0.0}]}")
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_MULTI_LINE or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
            gravity = Gravity.TOP
            minLines = 7
            maxLines = 12
            setPadding(18, 14, 18, 14)
        }
        val dialog = AlertDialog.Builder(this)
            .setTitle("AI Bridge · Blender")
            .setMessage("Вставь сюда команды, которые я подготовил для сцены. Кнопка «Передать сцену» отправит её описание в ChatGPT через меню Android.")
            .setView(editor)
            .setNegativeButton("Закрыть", null)
            .setNeutralButton("Передать сцену", null)
            .setPositiveButton("Выполнить", null)
            .create()
        dialog.setOnShowListener {
            dialog.getButton(AlertDialog.BUTTON_NEUTRAL).setOnClickListener {
                val share = Intent(Intent.ACTION_SEND).apply {
                    type = "text/plain"
                    putExtra(Intent.EXTRA_SUBJECT, "Blender Mobile scene")
                    putExtra(Intent.EXTRA_TEXT, renderer.exportState())
                }
                startActivity(Intent.createChooser(share, "Передать сцену в ChatGPT"))
            }
            dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener {
                try {
                    val message = renderer.executeCommands(editor.text.toString())
                    getSharedPreferences("blendermobile", MODE_PRIVATE).edit()
                        .putString("scene", renderer.save()).apply()
                    title.text = "BLENDER MOBILE  /  AI: $message"
                    Toast.makeText(this, message, Toast.LENGTH_LONG).show()
                    dialog.dismiss()
                } catch (error: Exception) {
                    Toast.makeText(this, "Команды не выполнены: " + error.message, Toast.LENGTH_LONG).show()
                }
            }
        }
        dialog.show()
    }

    @Deprecated("Use of the document picker result callback")
    override fun onActivityResult(requestCode: Int, resultCode: Int, data: Intent?) {
        super.onActivityResult(requestCode, resultCode, data)
        if (requestCode == exportRequest && resultCode == RESULT_OK) {
            val uri = data?.data
            if (uri != null) {
                try {
                    val output = requireNotNull(contentResolver.openOutputStream(uri)) { "Не удалось открыть файл для записи" }
                    output.bufferedWriter(Charsets.UTF_8).use { writer -> writer.write(pendingExport) }
                    Toast.makeText(this, "OBJ model exported. Import it in Unreal Mobile.", Toast.LENGTH_LONG).show()
                } catch (error: Exception) {
                    Toast.makeText(this, "Export failed: " + error.message, Toast.LENGTH_LONG).show()
                }
            }
        }
    }

    override fun onPause() {
        super.onPause()
        if (::viewport.isInitialized) viewport.onPause()
    }

    override fun onResume() {
        super.onResume()
        if (::viewport.isInitialized) viewport.onResume()
    }
}

private data class SceneObject(
    val type: Int,
    var x: Float,
    var y: Float,
    var z: Float,
    var scale: Float,
    var material: Int,
    var rotX: Float = 0f,
    var rotY: Float = 0f,
    var rotZ: Float = 0f,
    var mesh: FloatArray? = null
)

private class BlenderRenderer : GLSurfaceView.Renderer {
    private companion object {
        const val MAX_SCENE_OBJECTS = 500
        const val MAX_MESH_FLOATS = 900_000
        const val MAX_TOTAL_MESH_FLOATS = 1_800_000
        const val MAX_OBJ_CHARS = 24_000_000
        const val MAX_AI_SCRIPT_CHARS = 64_000
        const val MAX_SAVED_SCENE_CHARS = 48_000_000
    }

    private val objects = mutableListOf<SceneObject>()
    @Volatile private var selected = 0
    @Volatile private var angleX = -18f
    @Volatile private var angleY = 28f
    private var lastX = 0f
    private var lastY = 0f
    private var dragging = false
    private var gestureMoved = false
    private val vertexDragInverseMvp = FloatArray(16)
    private var vertexDragDepth = 0f
    private var vertexDragReady = false
    @Volatile private var selectedVertex = -1
    @Volatile private var vertexMoveMode = false
    @Volatile private var faceSelectMode = false
    @Volatile private var selectedFace = -1
    @Volatile private var edgeSelectMode = false
    @Volatile private var selectedEdgeA = -1
    @Volatile private var selectedEdgeB = -1
    @Volatile private var viewportWidth = 1
    @Volatile private var viewportHeight = 1
    private var program = 0
    private var positionHandle = 0
    private var mvpHandle = 0
    private var colorHandle = 0
    private lateinit var cube: FloatBuffer
    private lateinit var sphere: FloatBuffer
    private lateinit var cylinder: FloatBuffer
    private lateinit var plane: FloatBuffer
    private lateinit var faceHighlightBuffer: FloatBuffer
    private lateinit var edgeHighlightBuffer: FloatBuffer
    // Keep render colors in reusable arrays instead of allocating them every frame.
    private val objectPalette = arrayOf(
        floatArrayOf(0.95f, 0.42f, 0.13f, 1f),
        floatArrayOf(0.12f, 0.68f, 0.88f, 1f),
        floatArrayOf(0.28f, 0.78f, 0.42f, 1f),
        floatArrayOf(0.72f, 0.42f, 0.92f, 1f)
    )
    private val selectedObjectColor = floatArrayOf(1f, 0.82f, 0.28f, 1f)
    private val faceHighlightColor = floatArrayOf(1f, 0.72f, 0.08f, 1f)
    private val edgeHighlightColor = floatArrayOf(0.08f, 0.95f, 1f, 1f)
    private val vertexHighlightColor = floatArrayOf(1f, 0.12f, 0.08f, 1f)
    // Cache custom mesh buffers by scene index and source-array identity.
    // Mesh edits replace the FloatArray, which naturally invalidates one entry.
    private val customMeshBuffers = HashMap<Int, Pair<FloatArray, FloatBuffer>>()
    private val projection = FloatArray(16)
    private val view = FloatArray(16)
    private val vp = FloatArray(16)
    private val model = FloatArray(16)
    private val mvp = FloatArray(16)

    init {
        objects.add(SceneObject(0, 0f, 0f, 0f, 0.85f, 0))
    }

    @Synchronized
    fun addObject(type: Int) {
        require(objects.size < MAX_SCENE_OBJECTS) { "Достигнут лимит объектов: $MAX_SCENE_OBJECTS" }
        require(type in 0..3) { "Неизвестный тип объекта" }
        val n = objects.size
        objects.add(SceneObject(type, ((n % 3) - 1) * 1.35f, 0f, -(n / 3) * 1.35f, 0.85f, n % 4))
        selected = objects.lastIndex
        selectedVertex = -1
        selectedFace = -1
        selectedEdgeA = -1
        selectedEdgeB = -1
    }

    @Synchronized
    fun buildBankProps() {
        objects.clear()
        fun put(type: Int, x: Float, y: Float, z: Float, scale: Float, material: Int) {
            objects.add(SceneObject(type, x, y, z, scale, material))
        }
        // Modular bank lobby kit: floor, walls, teller counters, glass, vault, desks and waiting area.
        put(0, 0f, -0.62f, 0f, 2.7f, 2)
        put(0, 0f, 0.75f, -2.25f, 2.35f, 3)
        put(0, -2.2f, 0.45f, -0.25f, 2.05f, 3)
        put(0, 2.2f, 0.45f, -0.25f, 2.05f, 3)
        put(0, -1.35f, -0.1f, -0.8f, 0.76f, 0)
        put(0, 1.35f, -0.1f, -0.8f, 0.76f, 0)
        put(0, -1.35f, 0.65f, -0.8f, 0.58f, 1)
        put(0, 1.35f, 0.65f, -0.8f, 0.58f, 1)
        put(0, 0f, 0.2f, -2.0f, 0.88f, 1)
        put(0, 0f, -0.25f, 1.55f, 0.82f, 0)
        put(0, -1.7f, -0.26f, 1.15f, 0.48f, 3)
        put(0, 1.7f, -0.26f, 1.15f, 0.48f, 3)
        put(0, -2.25f, -0.2f, 1.25f, 0.42f, 1)
        put(0, 2.25f, -0.2f, 1.25f, 0.42f, 1)
        // Low-poly people: body and head pairs for the guard and three customers.
        put(0, 1.75f, 0.12f, -0.15f, 0.38f, 0)
        put(1, 1.75f, 0.58f, -0.15f, 0.22f, 3)
        put(0, -1.6f, -0.05f, 0.35f, 0.34f, 2)
        put(1, -1.6f, 0.36f, 0.35f, 0.2f, 3)
        put(0, 0f, -0.05f, 0.55f, 0.34f, 1)
        put(1, 0f, 0.36f, 0.55f, 0.2f, 3)
        put(0, 1.55f, -0.05f, 0.65f, 0.34f, 0)
        put(1, 1.55f, 0.36f, 0.65f, 0.2f, 3)
        selected = objects.lastIndex
        selectedFace = -1
        selectedVertex = -1
        selectedEdgeA = -1
        selectedEdgeB = -1
    }

    @Synchronized
    fun selectNext() {
        if (objects.isNotEmpty()) selected = (selected + 1) % objects.size
        selectedVertex = -1
        selectedFace = -1
        selectedEdgeA = -1
        selectedEdgeB = -1
    }

    @Synchronized
    fun moveSelected(dx: Float, dy: Float, dz: Float) {
        require(objects.isNotEmpty()) { "Нет объектов в сцене" }
        require(dx.isFinite() && dy.isFinite() && dz.isFinite()) { "Координаты должны быть конечными числами" }
        val item = objects[selected.coerceIn(0, objects.lastIndex)]
        item.x = (item.x + dx).coerceIn(-100f, 100f)
        item.y = (item.y + dy).coerceIn(-100f, 100f)
        item.z = (item.z + dz).coerceIn(-100f, 100f)
    }

    @Synchronized
    fun rotateSelected(dx: Float, dy: Float, dz: Float) {
        require(dx.isFinite() && dy.isFinite() && dz.isFinite()) { "Углы должны быть конечными числами" }
        require(objects.isNotEmpty()) { "Нет объектов в сцене" }
        val item = objects[selected.coerceIn(0, objects.lastIndex)]
        item.rotX = (item.rotX + dx) % 360f
        item.rotY = (item.rotY + dy) % 360f
        item.rotZ = (item.rotZ + dz) % 360f
    }

    @Synchronized
    fun setSelectedScale(value: Float) {
        require(value.isFinite() && value in 0.01f..100f) { "Масштаб должен быть от 0.01 до 100" }
        require(objects.isNotEmpty()) { "Нет объектов в сцене" }
        objects[selected.coerceIn(0, objects.lastIndex)].scale = value
    }

    @Synchronized
    fun setSelectedVertex(index: Int, x: Float, y: Float, z: Float) {
        require(x.isFinite() && y.isFinite() && z.isFinite()) { "Координаты должны быть конечными числами" }
        require(objects.isNotEmpty()) { "Нет объектов в сцене" }
        val item = objects[selected.coerceIn(0, objects.lastIndex)]
        val existingMesh = item.mesh
        val sourceVertices = existingMesh ?: meshVertices(item)
        if (existingMesh == null) ensureCustomMeshCapacity(sourceVertices.size)
        val vertices = sourceVertices.copyOf()
        require(index in 0 until vertices.size / 3) { "Индекс вершины вне диапазона 0–${vertices.size / 3 - 1}" }
        val base = index * 3
        vertices[base] = x.coerceIn(-100f, 100f)
        vertices[base + 1] = y.coerceIn(-100f, 100f)
        vertices[base + 2] = z.coerceIn(-100f, 100f)
        item.mesh = vertices
        selectedVertex = index
        selectedFace = -1
        selectedEdgeA = -1
        selectedEdgeB = -1
    }

    @Synchronized
    fun selectedVertexIndex(): Int = selectedVertex

    @Synchronized
    fun setVertexMoveMode(enabled: Boolean) {
        vertexMoveMode = enabled
    }

    @Synchronized
    fun setFaceSelectMode(enabled: Boolean) {
        faceSelectMode = enabled
        selectedFace = -1
        if (enabled) {
            selectedVertex = -1
            selectedEdgeA = -1
            selectedEdgeB = -1
        }
    }

    @Synchronized
    fun setEdgeSelectMode(enabled: Boolean) {
        edgeSelectMode = enabled
        selectedEdgeA = -1
        selectedEdgeB = -1
        if (enabled) {
            selectedVertex = -1
            selectedFace = -1
        }
    }

    @Synchronized
    fun pickFace(screenX: Float, screenY: Float): Int {
        if (gestureMoved) {
            gestureMoved = false
            return -1
        }
        val item = objects.getOrNull(selected) ?: return -1
        val vertices = meshVertices(item)
        val pickModel = FloatArray(16)
        val pickMvp = FloatArray(16)
        Matrix.setIdentityM(pickModel, 0)
        Matrix.rotateM(pickModel, 0, angleX, 1f, 0f, 0f)
        Matrix.rotateM(pickModel, 0, angleY, 0f, 1f, 0f)
        Matrix.translateM(pickModel, 0, item.x, item.y, item.z)
        Matrix.rotateM(pickModel, 0, item.rotX, 1f, 0f, 0f)
        Matrix.rotateM(pickModel, 0, item.rotY, 0f, 1f, 0f)
        Matrix.rotateM(pickModel, 0, item.rotZ, 0f, 0f, 1f)
        Matrix.scaleM(pickModel, 0, item.scale, item.scale, item.scale)
        Matrix.multiplyMM(pickMvp, 0, vp, 0, pickModel, 0)
        // Store screen coordinates and normalized depth for each mesh vertex.
        val points = ArrayList<FloatArray>(vertices.size / 3)
        val projected = FloatArray(4)
        for (i in vertices.indices step 3) {
            val p = floatArrayOf(vertices[i], vertices[i + 1], vertices[i + 2], 1f)
            Matrix.multiplyMV(projected, 0, pickMvp, 0, p, 0)
            if (projected[3] <= 0.001f) {
                points.add(floatArrayOf(Float.NaN, Float.NaN, Float.NaN))
            } else {
                val depth = projected[2] / projected[3]
                if (depth !in -1f..1f) points.add(floatArrayOf(Float.NaN, Float.NaN, Float.NaN))
                else points.add(floatArrayOf(
                    (projected[0] / projected[3] + 1f) * 0.5f * viewportWidth,
                    (1f - projected[1] / projected[3]) * 0.5f * viewportHeight,
                    depth
                ))
            }
        }
        var found = -1
        var nearestDepth = Float.POSITIVE_INFINITY
        for (face in 0 until vertices.size / 9) {
            val a = points[face * 3]
            val b = points[face * 3 + 1]
            val c = points[face * 3 + 2]
            if (!a[0].isFinite() || !b[0].isFinite() || !c[0].isFinite()) continue

            // Barycentric coordinates reject degenerate projected triangles and
            // provide a depth value at the exact touch position.
            val denominator = (b[1] - c[1]) * (a[0] - c[0]) +
                (c[0] - b[0]) * (a[1] - c[1])
            if (kotlin.math.abs(denominator) < 0.00001f) continue
            val weightA = ((b[1] - c[1]) * (screenX - c[0]) +
                (c[0] - b[0]) * (screenY - c[1])) / denominator
            val weightB = ((c[1] - a[1]) * (screenX - c[0]) +
                (a[0] - c[0]) * (screenY - c[1])) / denominator
            val weightC = 1f - weightA - weightB
            if (weightA < -0.0001f || weightB < -0.0001f || weightC < -0.0001f) continue

            val depth = weightA * a[2] + weightB * b[2] + weightC * c[2]
            if (depth !in -1f..1f) continue
            if (depth < nearestDepth - 0.00001f) {
                nearestDepth = depth
                found = face
            }
        }
        selectedFace = found
        return found
    }

    @Synchronized
    fun pickEdge(screenX: Float, screenY: Float): Int {
        if (gestureMoved) {
            gestureMoved = false
            return -1
        }
        val item = objects.getOrNull(selected) ?: return -1
        val vertices = meshVertices(item)
        val pickModel = FloatArray(16)
        val pickMvp = FloatArray(16)
        Matrix.setIdentityM(pickModel, 0)
        Matrix.rotateM(pickModel, 0, angleX, 1f, 0f, 0f)
        Matrix.rotateM(pickModel, 0, angleY, 0f, 1f, 0f)
        Matrix.translateM(pickModel, 0, item.x, item.y, item.z)
        Matrix.rotateM(pickModel, 0, item.rotX, 1f, 0f, 0f)
        Matrix.rotateM(pickModel, 0, item.rotY, 0f, 1f, 0f)
        Matrix.rotateM(pickModel, 0, item.rotZ, 0f, 0f, 1f)
        Matrix.scaleM(pickModel, 0, item.scale, item.scale, item.scale)
        Matrix.multiplyMM(pickMvp, 0, vp, 0, pickModel, 0)
        // Keep normalized depth as well as screen coordinates so overlapping
        // edges prefer the surface closest to the camera.
        val points = ArrayList<FloatArray>(vertices.size / 3)
        val projected = FloatArray(4)
        for (i in vertices.indices step 3) {
            val p = floatArrayOf(vertices[i], vertices[i + 1], vertices[i + 2], 1f)
            Matrix.multiplyMV(projected, 0, pickMvp, 0, p, 0)
            if (projected[3] <= 0.001f) {
                points.add(floatArrayOf(Float.NaN, Float.NaN, Float.NaN))
            } else {
                val depth = projected[2] / projected[3]
                if (depth !in -1f..1f) points.add(floatArrayOf(Float.NaN, Float.NaN, Float.NaN))
                else points.add(floatArrayOf(
                    (projected[0] / projected[3] + 1f) * 0.5f * viewportWidth,
                    (1f - projected[1] / projected[3]) * 0.5f * viewportHeight,
                    depth
                ))
            }
        }
        var bestDistance = 14f * 14f
        var bestDepth = Float.POSITIVE_INFINITY
        var bestA = -1
        var bestB = -1
        var edgeIndex = -1
        var currentEdge = 0
        for (triangle in 0 until vertices.size / 9) {
            val base = triangle * 3
            for (side in 0..2) {
                val aIndex = when (side) { 0 -> base; 1 -> base + 1; else -> base + 2 }
                val bIndex = when (side) { 0 -> base + 1; 1 -> base + 2; else -> base }
                val a = points[aIndex]
                val b = points[bIndex]
                if (a[0].isFinite() && b[0].isFinite()) {
                    val dx = b[0] - a[0]
                    val dy = b[1] - a[1]
                    val lengthSquared = dx * dx + dy * dy
                    val t = if (lengthSquared > 0.0001f) (((screenX - a[0]) * dx + (screenY - a[1]) * dy) / lengthSquared).coerceIn(0f, 1f) else 0f
                    val nearX = a[0] + t * dx
                    val nearY = a[1] + t * dy
                    val ex = screenX - nearX
                    val ey = screenY - nearY
                    val distance = ex * ex + ey * ey
                    val depth = a[2] + t * (b[2] - a[2])
                    val clearlyCloserOnScreen = distance < bestDistance - 0.5f
                    val sameScreenHit = kotlin.math.abs(distance - bestDistance) <= 0.5f
                    if (clearlyCloserOnScreen || (sameScreenHit && depth < bestDepth)) {
                        bestDistance = distance
                        bestDepth = depth
                        bestA = aIndex
                        bestB = bIndex
                        edgeIndex = currentEdge
                    }
                }
                currentEdge++
            }
        }
        selectedEdgeA = bestA
        selectedEdgeB = bestB
        selectedFace = -1
        selectedVertex = -1
        return edgeIndex
    }

    @Synchronized
    fun pickVertex(screenX: Float, screenY: Float): Int {
        if (gestureMoved) {
            gestureMoved = false
            return -1
        }
        val item = objects.getOrNull(selected) ?: return -1
        val vertices = meshVertices(item)
        val pickModel = FloatArray(16)
        val pickMvp = FloatArray(16)
        Matrix.setIdentityM(pickModel, 0)
        Matrix.rotateM(pickModel, 0, angleX, 1f, 0f, 0f)
        Matrix.rotateM(pickModel, 0, angleY, 0f, 1f, 0f)
        Matrix.translateM(pickModel, 0, item.x, item.y, item.z)
        Matrix.rotateM(pickModel, 0, item.rotX, 1f, 0f, 0f)
        Matrix.rotateM(pickModel, 0, item.rotY, 0f, 1f, 0f)
        Matrix.rotateM(pickModel, 0, item.rotZ, 0f, 0f, 1f)
        Matrix.scaleM(pickModel, 0, item.scale, item.scale, item.scale)
        Matrix.multiplyMM(pickMvp, 0, vp, 0, pickModel, 0)
        val point = FloatArray(4)
        val projected = FloatArray(4)
        var bestIndex = -1
        var bestDistance = 42f * 42f
        var bestDepth = Float.POSITIVE_INFINITY
        for (index in 0 until vertices.size / 3) {
            point[0] = vertices[index * 3]
            point[1] = vertices[index * 3 + 1]
            point[2] = vertices[index * 3 + 2]
            point[3] = 1f
            Matrix.multiplyMV(projected, 0, pickMvp, 0, point, 0)
            if (projected[3] <= 0.001f) continue
            val nx = projected[0] / projected[3]
            val ny = projected[1] / projected[3]
            val depth = projected[2] / projected[3]
            if (depth !in -1f..1f) continue
            val px = (nx + 1f) * 0.5f * viewportWidth
            val py = (1f - ny) * 0.5f * viewportHeight
            val dx = px - screenX
            val dy = py - screenY
            val distance = dx * dx + dy * dy
            val clearlyCloserOnScreen = distance < bestDistance - 0.5f
            val sameScreenHit = kotlin.math.abs(distance - bestDistance) <= 0.5f
            if (clearlyCloserOnScreen || (sameScreenHit && depth < bestDepth)) {
                bestDistance = distance
                bestDepth = depth
                bestIndex = index
            }
        }
        selectedVertex = bestIndex
        selectedFace = -1
        selectedEdgeA = -1
        selectedEdgeB = -1
        return bestIndex
    }

    private fun meshVertices(item: SceneObject): FloatArray = item.mesh ?: when (item.type) {
        1 -> sphereVertices(18, 24)
        2 -> cylinderVertices(24)
        3 -> planeVertices()
        else -> cubeVertices()
    }

    // Keep runtime mesh duplication/editing within the same aggregate budget
    // enforced when a project is loaded from disk.
    private fun ensureCustomMeshCapacity(additionalFloats: Int) {
        require(additionalFloats >= 0) { "Некорректный размер сетки" }
        var usedFloats = 0
        objects.forEach { item -> usedFloats += item.mesh?.size ?: 0 }
        require(additionalFloats <= MAX_TOTAL_MESH_FLOATS - usedFloats) {
            "Недостаточно памяти для сетки: достигнут лимит проекта"
        }
    }

    @Synchronized
    fun duplicateSelected() {
        if (objects.isEmpty()) return
        require(objects.size < MAX_SCENE_OBJECTS) { "Достигнут лимит объектов: $MAX_SCENE_OBJECTS" }
        val source = objects[selected.coerceIn(0, objects.lastIndex)]
        val sourceMesh = source.mesh
        if (sourceMesh != null) ensureCustomMeshCapacity(sourceMesh.size)
        objects.add(source.copy(x = source.x + 0.45f, z = source.z - 0.45f, mesh = sourceMesh?.copyOf()))
        selected = objects.lastIndex
        selectedVertex = -1
        selectedFace = -1
        selectedEdgeA = -1
        selectedEdgeB = -1
    }

    @Synchronized
    fun deleteSelected() {
        if (objects.size <= 1) return
        objects.removeAt(selected.coerceIn(0, objects.lastIndex))
        selected = objects.lastIndex
        selectedVertex = -1
        selectedFace = -1
        selectedEdgeA = -1
        selectedEdgeB = -1
    }

    @Synchronized
    fun nextMaterial() {
        if (objects.isNotEmpty()) {
            val item = objects[selected.coerceIn(0, objects.lastIndex)]
            item.material = (item.material + 1) % 4
        }
    }

    @Synchronized
    fun rotateStep() {
        angleY = (angleY + 35f) % 360f
        angleX = (angleX - 12f) % 360f
    }

    @Synchronized
    fun touch(x: Float, y: Float, down: Boolean) {
        if (down || !dragging) {
            lastX = x
            lastY = y
            dragging = true
            gestureMoved = false
            vertexDragReady = false
            if (vertexMoveMode && selectedVertex >= 0) {
                val item = objects.getOrNull(selected)
                if (item != null) {
                    val modelMatrix = FloatArray(16)
                    val objectMvp = FloatArray(16)
                    Matrix.setIdentityM(modelMatrix, 0)
                    Matrix.rotateM(modelMatrix, 0, angleX, 1f, 0f, 0f)
                    Matrix.rotateM(modelMatrix, 0, angleY, 0f, 1f, 0f)
                    Matrix.translateM(modelMatrix, 0, item.x, item.y, item.z)
                    Matrix.rotateM(modelMatrix, 0, item.rotX, 1f, 0f, 0f)
                    Matrix.rotateM(modelMatrix, 0, item.rotY, 0f, 1f, 0f)
                    Matrix.rotateM(modelMatrix, 0, item.rotZ, 0f, 0f, 1f)
                    Matrix.scaleM(modelMatrix, 0, item.scale, item.scale, item.scale)
                    Matrix.multiplyMM(objectMvp, 0, vp, 0, modelMatrix, 0)
                    val inverse = FloatArray(16)
                    if (Matrix.invertM(inverse, 0, objectMvp, 0)) {
                        val vertices = meshVertices(item)
                        val base = selectedVertex * 3
                        if (base + 2 < vertices.size) {
                            val point = floatArrayOf(vertices[base], vertices[base + 1], vertices[base + 2], 1f)
                            val clip = FloatArray(4)
                            Matrix.multiplyMV(clip, 0, objectMvp, 0, point, 0)
                            if (clip[3] > 0.001f) {
                                val depth = clip[2] / clip[3]
                                if (depth in -1f..1f) {
                                    System.arraycopy(inverse, 0, vertexDragInverseMvp, 0, 16)
                                    vertexDragDepth = depth
                                    vertexDragReady = true
                                }
                            }
                        }
                    }
                }
            }
            return
        }
        val dx = x - lastX
        val dy = y - lastY
        if (dx * dx + dy * dy > 64f) gestureMoved = true
        if (vertexMoveMode) {
            // In vertex-edit mode, never rotate the camera as a fallback.
            // A missing/invalid vertex drag plane should leave the scene untouched.
            if (selectedVertex >= 0 && vertexDragReady) {
                val item = objects.getOrNull(selected)
                if (item != null) {
                    val previous = screenToLocal(lastX, lastY, vertexDragDepth, vertexDragInverseMvp)
                    val current = screenToLocal(x, y, vertexDragDepth, vertexDragInverseMvp)
                    if (previous != null && current != null) {
                        val existingMesh = item.mesh
                        val sourceVertices = existingMesh ?: meshVertices(item)
                        if (existingMesh == null) ensureCustomMeshCapacity(sourceVertices.size)
                        val vertices = sourceVertices.copyOf()
                        val base = selectedVertex * 3
                        if (base + 2 < vertices.size) {
                            vertices[base] = (vertices[base] + current[0] - previous[0]).coerceIn(-100f, 100f)
                            vertices[base + 1] = (vertices[base + 1] + current[1] - previous[1]).coerceIn(-100f, 100f)
                            vertices[base + 2] = (vertices[base + 2] + current[2] - previous[2]).coerceIn(-100f, 100f)
                            item.mesh = vertices
                        }
                    }
                }
            }
        } else {
            angleY = (angleY + dx * 0.65f) % 360f
            angleX = (angleX + dy * 0.65f) % 360f
        }
        lastX = x
        lastY = y
    }

    private fun screenToLocal(
        screenX: Float, screenY: Float, depth: Float, inverseMvp: FloatArray
    ): FloatArray? {
        val ndc = floatArrayOf(
            2f * screenX / viewportWidth.coerceAtLeast(1) - 1f,
            1f - 2f * screenY / viewportHeight.coerceAtLeast(1),
            depth, 1f
        )
        val local = FloatArray(4)
        Matrix.multiplyMV(local, 0, inverseMvp, 0, ndc, 0)
        val w = local[3]
        if (!w.isFinite() || kotlin.math.abs(w) < 0.000001f) return null
        val x = local[0] / w
        val y = local[1] / w
        val z = local[2] / w
        if (!x.isFinite() || !y.isFinite() || !z.isFinite()) return null
        return floatArrayOf(x, y, z)
    }

    @Synchronized
    fun sceneSummary(): String = objects.size.toString() + " OBJECTS"

    @Synchronized
    fun save(): String {
        val array = JSONArray()
        objects.forEach { item ->
            array.put(JSONObject()
                .put("type", item.type)
                .put("x", item.x.toDouble())
                .put("y", item.y.toDouble())
                .put("z", item.z.toDouble())
                .put("scale", item.scale.toDouble())
                .put("material", item.material)
                .put("rotX", item.rotX.toDouble())
                .put("rotY", item.rotY.toDouble())
                .put("rotZ", item.rotZ.toDouble())
                .put("mesh", item.mesh?.let { mesh ->
                    JSONArray().also { values -> mesh.forEach { values.put(it.toDouble()) } }
                } ?: JSONObject.NULL))
        }
        return JSONObject().put("objects", array).put("selected", selected).toString()
    }

    @Synchronized
    fun load(data: String) {
        try {
            require(data.length <= MAX_SAVED_SCENE_CHARS) { "Файл проекта превышает безопасный лимит размера" }
            val root = JSONObject(data)
            // Accept both the legacy local format and the exported app/scene format.
            val scene = root.optJSONObject("scene") ?: root
            val array = scene.getJSONArray("objects")
            require(array.length() <= MAX_SCENE_OBJECTS) { "Слишком много объектов в проекте" }
            // Parse into a temporary list. A damaged or oversized file must never
            // erase the currently open scene or leave it half-imported.
            val loadedObjects = ArrayList<SceneObject>(array.length())
            var totalMeshFloats = 0
            for (i in 0 until array.length()) {
                val item = array.getJSONObject(i)
                fun safeFloat(key: String, default: Float, minimum: Float, maximum: Float): Float {
                    val parsed = item.optDouble(key, default.toDouble()).toFloat()
                    return if (parsed.isFinite()) parsed.coerceIn(minimum, maximum) else default
                }
                val loadedMesh = item.optJSONArray("mesh")?.let { meshArray ->
                    // Each editable mesh is a triangle soup: 9 floats per face.
                    require(meshArray.length() in 9..MAX_MESH_FLOATS && meshArray.length() % 9 == 0) {
                        "Некорректный размер сетки объекта ${i + 1}"
                    }
                    totalMeshFloats += meshArray.length()
                    require(totalMeshFloats <= MAX_TOTAL_MESH_FLOATS) {
                        "Слишком большой суммарный объём сеток в проекте"
                    }
                    val parsed = FloatArray(meshArray.length()) {
                        meshArray.optDouble(it, Double.NaN).toFloat()
                    }
                    require(parsed.all { it.isFinite() }) { "Некорректные координаты сетки объекта ${i + 1}" }
                    FloatArray(parsed.size) { parsed[it].coerceIn(-100f, 100f) }
                }
                loadedObjects.add(SceneObject(
                    item.optInt("type", 0).coerceIn(0, 3),
                    safeFloat("x", 0f, -100f, 100f),
                    safeFloat("y", 0f, -100f, 100f),
                    safeFloat("z", 0f, -100f, 100f),
                    safeFloat("scale", 0.85f, 0.01f, 100f),
                    item.optInt("material", 0).coerceIn(0, 3),
                    safeFloat("rotX", 0f, -360000f, 360000f) % 360f,
                    safeFloat("rotY", 0f, -360000f, 360000f) % 360f,
                    safeFloat("rotZ", 0f, -360000f, 360000f) % 360f,
                    loadedMesh
                ))
            }
            if (loadedObjects.isEmpty()) loadedObjects.add(SceneObject(0, 0f, 0f, 0f, 0.85f, 0))
            val loadedSelection = scene.optInt("selected", loadedObjects.lastIndex).coerceIn(0, loadedObjects.lastIndex)
            objects.clear()
            objects.addAll(loadedObjects)
            selected = loadedSelection
            // Imported scenes invalidate all component indices from the old mesh.
            selectedVertex = -1
            selectedFace = -1
            selectedEdgeA = -1
            selectedEdgeB = -1
            customMeshBuffers.clear()
        } catch (error: Exception) {
            // Preserve the live scene and report why the saved/imported data was rejected.
            throw IllegalArgumentException(
                "Не удалось загрузить проект: " + (error.message ?: "повреждённые данные"),
                error
            )
        }
    }

    private data class RenderSnapshot(
        val objects: List<SceneObject>,
        val angleX: Float,
        val angleY: Float,
        val selected: Int,
        val selectedVertex: Int,
        val selectedFace: Int,
        val selectedEdgeA: Int,
        val selectedEdgeB: Int
    )

    private data class ObjTransform(
        val scale: Float,
        val crx: Float, val srx: Float,
        val cry: Float, val sry: Float,
        val crz: Float, val srz: Float,
        val tx: Float, val ty: Float, val tz: Float
    )

    private fun objTransform(item: SceneObject): ObjTransform {
        val rx = Math.toRadians(item.rotX.toDouble())
        val ry = Math.toRadians(item.rotY.toDouble())
        val rz = Math.toRadians(item.rotZ.toDouble())
        return ObjTransform(
            item.scale,
            cos(rx).toFloat(), sin(rx).toFloat(),
            cos(ry).toFloat(), sin(ry).toFloat(),
            cos(rz).toFloat(), sin(rz).toFloat(),
            item.x, item.y, item.z
        )
    }

    @Synchronized
    fun toObj(): String {
        val out = StringBuilder("# Blender Mobile OBJ export\n")
        var nextIndex = 1
        objects.forEachIndexed { index, item ->
            out.append("o Object_").append(index + 1).append('\n')
            val mesh = meshVertices(item)
            require(mesh.isNotEmpty() && mesh.size % 9 == 0) {
                "Object " + (index + 1) + ": mesh must contain complete triangles"
            }
            require(mesh.all { it.isFinite() }) {
                "Object " + (index + 1) + ": invalid vertex coordinates"
            }
            val transform = objTransform(item)
            var i = 0
            while (i < mesh.size) {
                appendObjVertex(out, mesh[i], mesh[i + 1], mesh[i + 2], transform, index)
                appendObjVertex(out, mesh[i + 3], mesh[i + 4], mesh[i + 5], transform, index)
                appendObjVertex(out, mesh[i + 6], mesh[i + 7], mesh[i + 8], transform, index)
                out.append("f ").append(nextIndex).append(' ')
                    .append(nextIndex + 1).append(' ').append(nextIndex + 2).append('\n')
                require(out.length <= MAX_OBJ_CHARS) {
                    "OBJ-файл превышает безопасный лимит размера"
                }
                nextIndex += 3
                i += 9
            }
        }
        return out.toString()
    }


    @Synchronized
    fun exportState(): String {
        return JSONObject()
            .put("app", "blender-mobile")
            .put("version", 1)
            .put("scene", JSONObject(save()))
            .toString(2)
    }

    @Synchronized
    fun executeCommands(script: String): String {
        require(script.length <= MAX_AI_SCRIPT_CHARS) { "AI Bridge: слишком большой пакет команд" }
        val root = JSONObject(script)
        require(root.optInt("version", 1) == 1) { "Неизвестная версия команд" }
        val commands = root.getJSONArray("commands")
        require(commands.length() in 1..100) { "Нужно от 1 до 100 команд" }

        // Treat a command batch as one transaction: an invalid later command
        // must not leave the scene half-modified.
        val backupState = save()
        val backupAngleX = angleX
        val backupAngleY = angleY
        val backupVertex = selectedVertex
        val backupFace = selectedFace
        val backupEdgeA = selectedEdgeA
        val backupEdgeB = selectedEdgeB
        try {
            var done = 0
            for (i in 0 until commands.length()) {
                val command = commands.getJSONObject(i)
                when (command.getString("op")) {
                    "add" -> addObject(when (command.optString("type", "cube")) {
                        "cube" -> 0
                        "sphere" -> 1
                        "cylinder" -> 2
                        "plane" -> 3
                        else -> throw IllegalArgumentException("Неизвестный тип объекта: " + command.optString("type"))
                    })
                    "add_cube" -> addObject(0)
                    "add_sphere" -> addObject(1)
                    "add_cylinder" -> addObject(2)
                    "add_plane" -> addObject(3)
                    "build_bank_props" -> buildBankProps()
                    "duplicate" -> duplicateSelected()
                    "delete" -> deleteSelected()
                    "material_next" -> nextMaterial()
                    "move_selected" -> moveSelected(
                        command.optDouble("x", 0.0).toFloat(),
                        command.optDouble("y", 0.0).toFloat(),
                        command.optDouble("z", 0.0).toFloat()
                    )
                    "scale_selected" -> {
                        require(objects.isNotEmpty()) { "Нет выбранного объекта" }
                        setSelectedScale(command.optDouble("value", objects[selected.coerceIn(0, objects.lastIndex)].scale.toDouble()).toFloat())
                    }
                    "rotate_selected" -> rotateSelected(
                        command.optDouble("x", 0.0).toFloat(),
                        command.optDouble("y", 0.0).toFloat(),
                        command.optDouble("z", 0.0).toFloat()
                    )
                    "rotate_view" -> {
                        val deltaX = command.optDouble("x", 0.0).toFloat()
                        val deltaY = command.optDouble("y", 25.0).toFloat()
                        require(deltaX.isFinite() && deltaY.isFinite()) { "Угол обзора должен быть конечным числом" }
                        val nextX = angleX + deltaX
                        val nextY = angleY + deltaY
                        require(nextX.isFinite() && nextY.isFinite()) { "Слишком большое изменение угла обзора" }
                        angleX = nextX % 360f
                        angleY = nextY % 360f
                    }
                    "save" -> Unit
                    else -> throw IllegalArgumentException("Неизвестная команда: " + command.optString("op"))
                }
                done++
            }
            return "выполнено команд: $done"
        } catch (error: Exception) {
            load(backupState)
            angleX = backupAngleX
            angleY = backupAngleY
            selectedVertex = backupVertex
            selectedFace = backupFace
            selectedEdgeA = backupEdgeA
            selectedEdgeB = backupEdgeB
            throw error
        }
    }

    override fun onSurfaceCreated(gl: GL10?, config: EGLConfig?) {
        GLES20.glClearColor(0.105f, 0.115f, 0.135f, 1f)
        GLES20.glEnable(GLES20.GL_DEPTH_TEST)
        val vertex = "attribute vec3 aPosition; uniform mat4 uMVP; void main(){ gl_Position=uMVP*vec4(aPosition,1.0); gl_PointSize=18.0; }"
        val fragment = "precision mediump float; uniform vec4 uColor; void main(){ gl_FragColor=uColor; }"
        val vs = compile(GLES20.GL_VERTEX_SHADER, vertex)
        val fs = try {
            compile(GLES20.GL_FRAGMENT_SHADER, fragment)
        } catch (error: Exception) {
            GLES20.glDeleteShader(vs)
            throw error
        }
        program = GLES20.glCreateProgram()
        if (program == 0) {
            GLES20.glDeleteShader(vs)
            GLES20.glDeleteShader(fs)
            throw IllegalStateException("Не удалось создать OpenGL-программу")
        }
        GLES20.glAttachShader(program, vs)
        GLES20.glAttachShader(program, fs)
        GLES20.glLinkProgram(program)
        val linkStatus = IntArray(1)
        GLES20.glGetProgramiv(program, GLES20.GL_LINK_STATUS, linkStatus, 0)
        if (linkStatus[0] != GLES20.GL_TRUE) {
            val info = GLES20.glGetProgramInfoLog(program)
            GLES20.glDetachShader(program, vs)
            GLES20.glDetachShader(program, fs)
            GLES20.glDeleteShader(vs)
            GLES20.glDeleteShader(fs)
            GLES20.glDeleteProgram(program)
            program = 0
            throw IllegalStateException("Не удалось скомпоновать OpenGL-программу: $info")
        }
        GLES20.glDetachShader(program, vs)
        GLES20.glDetachShader(program, fs)
        GLES20.glDeleteShader(vs)
        GLES20.glDeleteShader(fs)
        positionHandle = GLES20.glGetAttribLocation(program, "aPosition")
        mvpHandle = GLES20.glGetUniformLocation(program, "uMVP")
        colorHandle = GLES20.glGetUniformLocation(program, "uColor")
        check(positionHandle >= 0 && mvpHandle >= 0 && colorHandle >= 0) {
            "OpenGL не вернул обязательные атрибуты и uniform-переменные программы"
        }
        cube = buffer(cubeVertices())
        sphere = buffer(sphereVertices(18, 24))
        cylinder = buffer(cylinderVertices(24))
        plane = buffer(planeVertices())
        faceHighlightBuffer = buffer(FloatArray(9))
        edgeHighlightBuffer = buffer(FloatArray(6))
        customMeshBuffers.clear()
    }

    override fun onSurfaceChanged(gl: GL10?, width: Int, height: Int) {
        viewportWidth = width.coerceAtLeast(1)
        viewportHeight = height.coerceAtLeast(1)
        GLES20.glViewport(0, 0, width, height)
        Matrix.perspectiveM(projection, 0, 45f, width.toFloat() / height.coerceAtLeast(1), 0.1f, 100f)
        Matrix.setLookAtM(view, 0, 0f, 0.3f, 5.2f, 0f, 0f, 0f, 0f, 1f, 0f)
        Matrix.multiplyMM(vp, 0, projection, 0, view, 0)
    }

    override fun onDrawFrame(gl: GL10?) {
        GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT or GLES20.GL_DEPTH_BUFFER_BIT)
        GLES20.glUseProgram(program)
        val frame = synchronized(this) {
            RenderSnapshot(
                objects.map { it.copy() },
                angleX, angleY, selected, selectedVertex,
                selectedFace, selectedEdgeA, selectedEdgeB
            )
        }
        val snapshot = frame.objects
        synchronized(this) {
            customMeshBuffers.keys.removeAll { index ->
                index >= snapshot.size || snapshot[index].mesh == null
            }
        }
        snapshot.forEachIndexed { index, item ->
            Matrix.setIdentityM(model, 0)
            Matrix.rotateM(model, 0, frame.angleX, 1f, 0f, 0f)
            Matrix.rotateM(model, 0, frame.angleY, 0f, 1f, 0f)
            Matrix.translateM(model, 0, item.x, item.y, item.z)
            Matrix.rotateM(model, 0, item.rotX, 1f, 0f, 0f)
            Matrix.rotateM(model, 0, item.rotY, 0f, 1f, 0f)
            Matrix.rotateM(model, 0, item.rotZ, 0f, 0f, 1f)
            Matrix.scaleM(model, 0, item.scale, item.scale, item.scale)
            Matrix.multiplyMM(mvp, 0, vp, 0, model, 0)
            GLES20.glUniformMatrix4fv(mvpHandle, 1, false, mvp, 0)
            val drawColor = if (index == frame.selected) selectedObjectColor else objectPalette[item.material.coerceIn(0, objectPalette.lastIndex)]
            GLES20.glUniform4fv(colorHandle, 1, drawColor, 0)
            val mesh = item.mesh?.let { source ->
                // Scene loading can invalidate the cache from the UI thread.
                // Keep all cache map access under the same renderer lock.
                synchronized(this) {
                    val cached = customMeshBuffers[index]
                    if (cached != null && cached.first === source) cached.second
                    else buffer(source).also { customMeshBuffers[index] = Pair(source, it) }
                }
            } ?: when (item.type) {
                1 -> sphere
                2 -> cylinder
                3 -> plane
                else -> cube
            }
            mesh.position(0)
            GLES20.glEnableVertexAttribArray(positionHandle)
            GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, mesh)
            GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, mesh.capacity() / 3)
            if (index == frame.selected && frame.selectedFace >= 0 && frame.selectedFace < mesh.capacity() / 9) {
                val start = frame.selectedFace * 9
                if (start + 8 < mesh.capacity()) {
                    // Read the selected triangle from the existing mesh buffer.
                    // Avoid regenerating a full sphere or cylinder every frame.
                    faceHighlightBuffer.clear()
                    for (vertex in start until start + 9) faceHighlightBuffer.put(mesh.get(vertex))
                    faceHighlightBuffer.position(0)
                    GLES20.glEnable(GLES20.GL_POLYGON_OFFSET_FILL)
                    GLES20.glPolygonOffset(-1f, -1f)
                    GLES20.glUniform4fv(colorHandle, 1, faceHighlightColor, 0)
                    GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, faceHighlightBuffer)
                    GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, 3)
                    GLES20.glDisable(GLES20.GL_POLYGON_OFFSET_FILL)
                }
            }
            if (index == frame.selected && frame.selectedEdgeA >= 0 && frame.selectedEdgeB >= 0 && frame.selectedEdgeA * 3 + 2 < mesh.capacity() && frame.selectedEdgeB * 3 + 2 < mesh.capacity()) {
                edgeHighlightBuffer.clear()
                edgeHighlightBuffer.put(mesh.get(frame.selectedEdgeA * 3))
                edgeHighlightBuffer.put(mesh.get(frame.selectedEdgeA * 3 + 1))
                edgeHighlightBuffer.put(mesh.get(frame.selectedEdgeA * 3 + 2))
                edgeHighlightBuffer.put(mesh.get(frame.selectedEdgeB * 3))
                edgeHighlightBuffer.put(mesh.get(frame.selectedEdgeB * 3 + 1))
                edgeHighlightBuffer.put(mesh.get(frame.selectedEdgeB * 3 + 2))
                edgeHighlightBuffer.position(0)
                GLES20.glUniform4fv(colorHandle, 1, edgeHighlightColor, 0)
                GLES20.glLineWidth(4f)
                // Keep the edge visible on its own surface, but occlude its hidden parts.
                GLES20.glDepthFunc(GLES20.GL_LEQUAL)
                GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, edgeHighlightBuffer)
                GLES20.glDrawArrays(GLES20.GL_LINES, 0, 2)
                GLES20.glDepthFunc(GLES20.GL_LESS)
            }
            if (index == frame.selected && frame.selectedVertex in 0 until mesh.capacity() / 3) {
                GLES20.glUniform4fv(colorHandle, 1, vertexHighlightColor, 0)
                mesh.position(frame.selectedVertex * 3)
                GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, mesh)
                GLES20.glDrawArrays(GLES20.GL_POINTS, 0, 1)
            }
            GLES20.glDisableVertexAttribArray(positionHandle)
        }
    }

    private fun compile(type: Int, source: String): Int {
        val shader = GLES20.glCreateShader(type)
        check(shader != 0) { "Не удалось создать OpenGL-шейдер" }
        GLES20.glShaderSource(shader, source)
        GLES20.glCompileShader(shader)
        val status = IntArray(1)
        GLES20.glGetShaderiv(shader, GLES20.GL_COMPILE_STATUS, status, 0)
        if (status[0] != GLES20.GL_TRUE) {
            val info = GLES20.glGetShaderInfoLog(shader)
            GLES20.glDeleteShader(shader)
            throw IllegalStateException("Не удалось скомпилировать OpenGL-шейдер: $info")
        }
        return shader
    }

    private fun buffer(values: FloatArray): FloatBuffer =
        ByteBuffer.allocateDirect(values.size * 4).order(ByteOrder.nativeOrder()).asFloatBuffer().put(values).also { it.position(0) }

    private fun cubeVertices(): FloatArray {
        val p = arrayOf(
            floatArrayOf(-1f, -1f, 1f), floatArrayOf(1f, -1f, 1f), floatArrayOf(1f, 1f, 1f), floatArrayOf(-1f, 1f, 1f),
            floatArrayOf(1f, -1f, -1f), floatArrayOf(-1f, -1f, -1f), floatArrayOf(-1f, 1f, -1f), floatArrayOf(1f, 1f, -1f)
        )
        val faces = arrayOf(
            intArrayOf(0, 1, 2, 3), intArrayOf(4, 5, 6, 7), intArrayOf(5, 0, 3, 6),
            intArrayOf(1, 4, 7, 2), intArrayOf(3, 2, 7, 6), intArrayOf(5, 4, 1, 0)
        )
        val out = ArrayList<Float>(108)
        for (face in faces) for (i in intArrayOf(0, 1, 2, 0, 2, 3)) {
            for (v in p[face[i]]) out.add(v * 0.85f)
        }
        return out.toFloatArray()
    }

    private fun appendObjVertex(
        out: StringBuilder,
        px: Float,
        py: Float,
        pz: Float,
        transform: ObjTransform,
        objectIndex: Int
    ) {
        var x = px * transform.scale
        var y = py * transform.scale
        var z = pz * transform.scale
        val rotatedY = y * transform.crx - z * transform.srx
        val rotatedZ = y * transform.srx + z * transform.crx
        y = rotatedY; z = rotatedZ
        val rotatedX = x * transform.cry + z * transform.sry
        val finalZ = -x * transform.sry + z * transform.cry
        x = rotatedX; z = finalZ
        val finalX = x * transform.crz - y * transform.srz + transform.tx
        val finalY = x * transform.srz + y * transform.crz + transform.ty
        val worldZ = z + transform.tz
        require(finalX.isFinite() && finalY.isFinite() && worldZ.isFinite()) {
            "Object " + (objectIndex + 1) + ": transform produced invalid coordinates"
        }
        out.append("v ").append(finalX).append(' ')
            .append(finalY).append(' ').append(worldZ).append('\n')
        require(out.length <= MAX_OBJ_CHARS) {
            "OBJ-файл превышает безопасный лимит размера"
        }
    }

    private fun planeVertices(): FloatArray = floatArrayOf(
        -1.5f, 0f, -1.5f,  1.5f, 0f, -1.5f,  1.5f, 0f, 1.5f,
        -1.5f, 0f, -1.5f,  1.5f, 0f, 1.5f,  -1.5f, 0f, 1.5f
    )

    private fun cylinderVertices(slices: Int): FloatArray {
        val out = ArrayList<Float>(slices * 36)
        val radius = 0.85f
        val halfHeight = 0.85f
        for (i in 0 until slices) {
            val a0 = 2.0 * Math.PI * i / slices
            val a1 = 2.0 * Math.PI * (i + 1) / slices
            val x0 = (cos(a0) * radius).toFloat()
            val z0 = (sin(a0) * radius).toFloat()
            val x1 = (cos(a1) * radius).toFloat()
            val z1 = (sin(a1) * radius).toFloat()
            val b0 = floatArrayOf(x0, -halfHeight, z0)
            val t0 = floatArrayOf(x0, halfHeight, z0)
            val b1 = floatArrayOf(x1, -halfHeight, z1)
            val t1 = floatArrayOf(x1, halfHeight, z1)
            for (v in arrayOf(b0, t0, t1, b0, t1, b1,
                floatArrayOf(0f, halfHeight, 0f), t0, t1,
                floatArrayOf(0f, -halfHeight, 0f), b1, b0)) {
                out.add(v[0]); out.add(v[1]); out.add(v[2])
            }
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
}
