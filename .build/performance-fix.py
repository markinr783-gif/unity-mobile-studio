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

renderer_path.write_text(renderer)
viewport_path.write_text(viewport)
manifest_path.write_text(manifest)
print("Applied mobile performance optimizations.")
