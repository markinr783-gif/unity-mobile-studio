from pathlib import Path

root = Path("UnityMobileStudio/app/src/main")
renderer_path = root / "java/com/unitymobilestudio/engine/SceneRenderer.kt"
viewport_path = root / "java/com/unitymobilestudio/engine/ViewportView.kt"
manifest_path = root / "AndroidManifest.xml"

renderer = renderer_path.read_text()
replacements = [
    (
'''    fun setObjects(value: List<SceneObject>) = synchronized(lock) { objects = value.toList() }
    fun setSelectedObject(value: String?) = synchronized(lock) { selectedObjectId = value }
''',
'''    fun setScene(value: List<SceneObject>, selectedId: String?): Boolean = synchronized(lock) {
        val sceneChanged = objects != value
        val selectionChanged = selectedObjectId != selectedId
        if (!sceneChanged && !selectionChanged) return@synchronized false
        if (sceneChanged) objects = value.toList()
        selectedObjectId = selectedId
        true
    }
'''
    ),
    (
'''meshes["Sphere"] = buffer(sphereVertices(16, 24))''',
'''meshes["Sphere"] = buffer(sphereVertices(12, 18))'''
    ),
    (
'''meshes["Cylinder"] = buffer(cylinderVertices(28))''',
'''meshes["Cylinder"] = buffer(cylinderVertices(20))'''
    ),
    (
'''            if (obj.type in listOf("Camera", "Light")) return@forEach''',
'''            if (obj.type == "Camera" || obj.type == "Light") return@forEach'''
    ),
    (
'''            GLES20.glUniform4fv(colorHandle, 1, colorToFloats(renderColor), 0)
            GLES20.glEnableVertexAttribArray(positionHandle)
            GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, mesh)
            GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, mesh.limit() / 3)
            GLES20.glDisableVertexAttribArray(positionHandle)''',
'''            GLES20.glUniform4f(
                colorHandle,
                ((renderColor shr 16) and 255) / 255f,
                ((renderColor shr 8) and 255) / 255f,
                (renderColor and 255) / 255f,
                ((renderColor ushr 24) and 255) / 255f
            )
            mesh.position(0)
            GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, mesh)
            GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, mesh.limit() / 3)'''
    ),
    (
'''        GLES20.glUseProgram(program)
        drawGrid()
        objects.forEach { obj ->''',
'''        GLES20.glUseProgram(program)
        GLES20.glEnableVertexAttribArray(positionHandle)
        drawGrid()
        objects.forEach { obj ->'''
    ),
    (
'''            GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, mesh.limit() / 3)
        }
    }

    private fun updateCameraMatrices()''',
'''            GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, mesh.limit() / 3)
        }
        GLES20.glDisableVertexAttribArray(positionHandle)
    }

    private fun updateCameraMatrices()'''
    ),
    (
'''        GLES20.glEnableVertexAttribArray(positionHandle)
        GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, grid)
        GLES20.glLineWidth(1f)
        GLES20.glDrawArrays(GLES20.GL_LINES, 0, gridVertexCount)
        GLES20.glDisableVertexAttribArray(positionHandle)''',
'''        grid.position(0)
        GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, grid)
        GLES20.glDrawArrays(GLES20.GL_LINES, 0, gridVertexCount)'''
    ),
    (
'''        GLES20.glCullFace(GLES20.GL_BACK)''',
'''        GLES20.glCullFace(GLES20.GL_BACK)
        GLES20.glLineWidth(1f)'''
    ),
    (
'''    private fun colorToFloats(color: Int) = floatArrayOf(
        ((color shr 16) and 255) / 255f, ((color shr 8) and 255) / 255f,
        (color and 255) / 255f, ((color ushr 24) and 255) / 255f
    )

''',
''' '''
    )
]
for old, new in replacements:
    if old not in renderer:
        raise SystemExit("SceneRenderer patch target not found: " + old[:80].replace("\n", " "))
    renderer = renderer.replace(old, new, 1)

viewport = viewport_path.read_text()
viewport_replacements = [
    (
'''            sceneRenderer.zoom(detector.scaleFactor)
            return true''',
'''            sceneRenderer.zoom(detector.scaleFactor)
            requestRender()
            return true'''
    ),
    (
'''            sceneRenderer.orbit(-distanceX, -distanceY)
            return true''',
'''            sceneRenderer.orbit(-distanceX, -distanceY)
            requestRender()
            return true'''
    ),
    (
'''        renderMode = RENDERMODE_CONTINUOUSLY''',
'''        // A static editor viewport should not redraw 60+ times per second while idle.
        renderMode = RENDERMODE_WHEN_DIRTY'''
    ),
    (
'''    fun setObjects(objects: List<SceneObject>, selectedId: String? = null) {
        sceneRenderer.setObjects(objects)
        sceneRenderer.setSelectedObject(selectedId)
    }''',
'''    fun setObjects(objects: List<SceneObject>, selectedId: String? = null) {
        if (sceneRenderer.setScene(objects, selectedId)) requestRender()
    }'''
    )
]
for old, new in viewport_replacements:
    if old not in viewport:
        raise SystemExit("ViewportView patch target not found: " + old[:80].replace("\n", " "))
    viewport = viewport.replace(old, new, 1)

manifest = manifest_path.read_text()
if 'android:hardwareAccelerated="true"' not in manifest:
    manifest = manifest.replace(
        'android:allowBackup="true" android:supportsRtl="true"',
        'android:allowBackup="true" android:hardwareAccelerated="true" android:supportsRtl="true"'
    )


# Additional mobile optimizations: GPU-resident meshes, cached object transforms,
# stable Compose scene snapshots, and viewport gesture isolation.
renderer_optimizations = [
    (
'''    private val meshes = mutableMapOf<String, FloatBuffer>()
    private lateinit var grid: FloatBuffer
    private var gridVertexCount = 0''',
'''    private data class GpuMesh(val bufferId: Int, val vertexCount: Int)
    private data class RenderItem(
        val id: String,
        val meshType: String,
        val red: Float, val green: Float, val blue: Float, val alpha: Float,
        val modelMatrix: FloatArray
    )
    private var renderItems: List<RenderItem> = emptyList()
    private val meshes = mutableMapOf<String, GpuMesh>()
    private lateinit var grid: GpuMesh'''
    ),
    (
'''        if (sceneChanged) objects = value.toList()
        selectedObjectId = selectedId
        true
    }
    fun orbit''',
'''        if (sceneChanged) {
            objects = value.toList()
            renderItems = objects.asSequence()
                .filter { it.type != "Camera" && it.type != "Light" }
                .map { createRenderItem(it) }
                .toList()
        }
        selectedObjectId = selectedId
        true
    }

    private fun createRenderItem(obj: SceneObject): RenderItem {
        val matrix = FloatArray(16)
        Matrix.setIdentityM(matrix, 0)
        Matrix.translateM(matrix, 0, obj.x, obj.y, obj.z)
        Matrix.rotateM(matrix, 0, obj.rx, 1f, 0f, 0f)
        Matrix.rotateM(matrix, 0, obj.ry, 0f, 1f, 0f)
        Matrix.rotateM(matrix, 0, obj.rz, 0f, 0f, 1f)
        Matrix.scaleM(matrix, 0, obj.sx, obj.sy, obj.sz)
        return RenderItem(
            obj.id, obj.type,
            ((obj.color shr 16) and 255) / 255f,
            ((obj.color shr 8) and 255) / 255f,
            (obj.color and 255) / 255f,
            ((obj.color ushr 24) and 255) / 255f,
            matrix
        )
    }

    fun orbit'''
    ),
    (
'''        meshes["Cube"] = buffer(cubeVertices())
        meshes["Sphere"] = buffer(sphereVertices(12, 18))
        meshes["Cylinder"] = buffer(cylinderVertices(20))
        grid = buffer(gridVertices())
        gridVertexCount = 84''',
'''        // Upload static geometry once; avoid client-side vertex arrays during each frame.
        meshes.clear()
        meshes["Cube"] = uploadMesh(cubeVertices())
        meshes["Sphere"] = uploadMesh(sphereVertices(12, 18))
        meshes["Cylinder"] = uploadMesh(cylinderVertices(20))
        grid = uploadMesh(gridVertices())'''
    ),
    (
'''        objects.forEach { obj ->
            if (obj.type == "Camera" || obj.type == "Light") return@forEach
            val mesh = meshes[obj.type] ?: meshes["Cube"] ?: return@forEach
            Matrix.setIdentityM(model, 0)
            Matrix.translateM(model, 0, obj.x, obj.y, obj.z)
            Matrix.rotateM(model, 0, obj.rx, 1f, 0f, 0f)
            Matrix.rotateM(model, 0, obj.ry, 0f, 1f, 0f)
            Matrix.rotateM(model, 0, obj.rz, 0f, 0f, 1f)
            Matrix.scaleM(model, 0, obj.sx, obj.sy, obj.sz)
            Matrix.multiplyMM(mvp, 0, viewProjection, 0, model, 0)
            GLES20.glUniformMatrix4fv(mvpHandle, 1, false, mvp, 0)
            val renderColor = if (obj.id == selectedObjectId) 0xFFFFD166.toInt() else obj.color
            GLES20.glUniform4f(
                colorHandle,
                ((renderColor shr 16) and 255) / 255f,
                ((renderColor shr 8) and 255) / 255f,
                (renderColor and 255) / 255f,
                ((renderColor ushr 24) and 255) / 255f
            )
            mesh.position(0)
            GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, mesh)
            GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, mesh.limit() / 3)
        }
        GLES20.glDisableVertexAttribArray(positionHandle)''',
'''        for (item in renderItems) {
            val mesh = meshes[item.meshType] ?: meshes["Cube"] ?: continue
            // Object transforms only change with the scene, not with camera motion.
            Matrix.multiplyMM(mvp, 0, viewProjection, 0, item.modelMatrix, 0)
            GLES20.glUniformMatrix4fv(mvpHandle, 1, false, mvp, 0)
            if (item.id == selectedObjectId) {
                GLES20.glUniform4f(colorHandle, 1f, 0.81960785f, 0.4f, 1f)
            } else {
                GLES20.glUniform4f(colorHandle, item.red, item.green, item.blue, item.alpha)
            }
            GLES20.glBindBuffer(GLES20.GL_ARRAY_BUFFER, mesh.bufferId)
            GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, 0)
            GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, mesh.vertexCount)
        }
        GLES20.glDisableVertexAttribArray(positionHandle)
        GLES20.glBindBuffer(GLES20.GL_ARRAY_BUFFER, 0)'''
    ),
    (
'''    private fun drawGrid() {
        Matrix.setIdentityM(temp, 0)
        Matrix.multiplyMM(mvp, 0, viewProjection, 0, temp, 0)
        GLES20.glUniformMatrix4fv(mvpHandle, 1, false, mvp, 0)
        GLES20.glUniform4f(colorHandle, 0.20f, 0.25f, 0.33f, 1f)
        grid.position(0)
        GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, grid)
        GLES20.glDrawArrays(GLES20.GL_LINES, 0, gridVertexCount)
    }''',
'''    private fun drawGrid() {
        GLES20.glUniformMatrix4fv(mvpHandle, 1, false, viewProjection, 0)
        GLES20.glUniform4f(colorHandle, 0.20f, 0.25f, 0.33f, 1f)
        GLES20.glBindBuffer(GLES20.GL_ARRAY_BUFFER, grid.bufferId)
        GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, 0)
        GLES20.glDrawArrays(GLES20.GL_LINES, 0, grid.vertexCount)
    }'''
    ),
    (
'''    private fun buffer(values: FloatArray): FloatBuffer = ByteBuffer.allocateDirect(values.size * 4)
        .order(ByteOrder.nativeOrder()).asFloatBuffer().apply { put(values); position(0) }
''',
'''    private fun uploadMesh(values: FloatArray): GpuMesh {
        val ids = IntArray(1)
        GLES20.glGenBuffers(1, ids, 0)
        val data = ByteBuffer.allocateDirect(values.size * 4)
            .order(ByteOrder.nativeOrder()).asFloatBuffer().apply { put(values); position(0) }
        GLES20.glBindBuffer(GLES20.GL_ARRAY_BUFFER, ids[0])
        GLES20.glBufferData(GLES20.GL_ARRAY_BUFFER, values.size * 4, data, GLES20.GL_STATIC_DRAW)
        GLES20.glBindBuffer(GLES20.GL_ARRAY_BUFFER, 0)
        return GpuMesh(ids[0], values.size / 3)
    }
'''
    ),
    (
'''        val clip = FloatArray(4)
        val threshold = (width.coerceAtMost(height) * 0.16f).coerceAtLeast(54f)
        objects.forEach { obj ->
            if (obj.type == "Camera" || obj.type == "Light") return@forEach
            val point = floatArrayOf(obj.x, obj.y, obj.z, 1f)
            Matrix.multiplyMV(clip, 0, viewProjection, 0, point, 0)''',
'''        val clip = FloatArray(4)
        val point = FloatArray(4)
        val threshold = (width.coerceAtMost(height) * 0.16f).coerceAtLeast(54f)
        objects.forEach { obj ->
            if (obj.type == "Camera" || obj.type == "Light") return@forEach
            point[0] = obj.x; point[1] = obj.y; point[2] = obj.z; point[3] = 1f
            Matrix.multiplyMV(clip, 0, viewProjection, 0, point, 0)'''
    )
]
for old, new in renderer_optimizations:
    if old not in renderer:
        raise SystemExit("SceneRenderer optimization target not found: " + old[:80].replace("\n", " "))
    renderer = renderer.replace(old, new, 1)
renderer = renderer.replace("    private val model = FloatArray(16)\n", "", 1)
renderer = renderer.replace("    private val temp = FloatArray(16)\n", "", 1)

main_path = root / "java/com/unitymobilestudio/MainActivity.kt"
main = main_path.read_text()
main_optimizations = [
    (
'''    var selectedId by remember { mutableStateOf(scene.firstOrNull { it.type == "Cube" }?.id ?: scene.firstOrNull()?.id.orEmpty()) }
    var mode by remember { mutableStateOf(TransformMode.POSITION) }''',
'''    var selectedId by remember { mutableStateOf(scene.firstOrNull { it.type == "Cube" }?.id ?: scene.firstOrNull()?.id.orEmpty()) }
    var sceneRevision by remember { mutableIntStateOf(0) }
    // Keep an immutable viewport snapshot stable across unrelated UI recompositions.
    val viewportObjects = remember(sceneRevision) { scene.toList() }
    var mode by remember { mutableStateOf(TransformMode.POSITION) }'''
    ),
    (
'''    val selected = scene.firstOrNull { it.id == selectedId }''',
'''    val selected = remember(sceneRevision, selectedId) { scene.firstOrNull { it.id == selectedId } }'''
    ),
    (
'''        scene.add(obj); selectedId = obj.id; playing = false''',
'''        scene.add(obj); sceneRevision++; selectedId = obj.id; playing = false'''
    ),
    (
'''        scene[currentIndex] = updated''',
'''        scene[currentIndex] = updated
        sceneRevision++'''
    ),
    (
'''                        scene.clear(); scene.addAll(loaded); selectedId = scene.firstOrNull()?.id.orEmpty()''',
'''                        scene.clear(); scene.addAll(loaded); sceneRevision++; selectedId = scene.firstOrNull()?.id.orEmpty()'''
    ),
    (
'''                            setObjects(scene.toList(), selectedId)''',
'''                            setObjects(viewportObjects, selectedId)'''
    ),
    (
'''                        update = { it.setObjects(scene.toList(), selectedId) },''',
'''                        update = { it.setObjects(viewportObjects, selectedId) },'''
    ),
    (
'''                            scene.removeAt(index); selectedId = scene.firstOrNull { it.type == "Cube" }?.id ?: scene.firstOrNull()?.id.orEmpty()''',
'''                            scene.removeAt(index); sceneRevision++; selectedId = scene.firstOrNull { it.type == "Cube" }?.id ?: scene.firstOrNull()?.id.orEmpty()'''
    )
]
for old, new in main_optimizations:
    if old not in main:
        raise SystemExit("MainActivity optimization target not found: " + old[:80].replace("\n", " "))
    main = main.replace(old, new, 1)
# Continue using the viewport content already patched above; do not reread
# the unmodified source file and accidentally discard the first-stage changes.
old_touch = '''    override fun onTouchEvent(event: MotionEvent): Boolean {
        scaleDetector.onTouchEvent(event)'''
new_touch = '''    override fun onTouchEvent(event: MotionEvent): Boolean {
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN -> parent?.requestDisallowInterceptTouchEvent(true)
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> parent?.requestDisallowInterceptTouchEvent(false)
        }
        scaleDetector.onTouchEvent(event)'''
if old_touch not in viewport:
    raise SystemExit("ViewportView touch optimization target not found")
viewport = viewport.replace(old_touch, new_touch, 1)


# Give the performance test build its own package identity so it can be
# installed alongside the currently installed app without removing its data.
app_gradle_path = root.parent.parent / "build.gradle.kts"
app_gradle = app_gradle_path.read_text()
app_gradle = app_gradle.replace(
    'applicationId = "com.unitymobilestudio"',
    'applicationId = "com.unitymobilestudio.next"'
)
app_gradle = app_gradle.replace("versionCode = 1", "versionCode = 2")
app_gradle = app_gradle.replace('versionName = "0.1.0"', 'versionName = "0.6.0"')
app_gradle_path.write_text(app_gradle)
manifest = manifest.replace(
    'android:label="Unity Mobile Studio"',
    'android:label="Unity Mobile Studio 0.6"'
)

renderer_path.write_text(renderer)
viewport_path.write_text(viewport)
manifest_path.write_text(manifest)
print("Applied mobile performance optimizations.")
