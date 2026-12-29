package com.markin.blendermobile

import android.app.Activity
import android.graphics.Color
import android.opengl.GLES20
import android.opengl.GLSurfaceView
import android.opengl.Matrix
import android.os.Bundle
import android.view.Gravity
import android.view.MotionEvent
import android.widget.Button
import android.widget.HorizontalScrollView
import android.widget.LinearLayout
import android.widget.TextView
import android.widget.Toast
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.FloatBuffer
import javax.microedition.khronos.egl.EGLConfig
import javax.microedition.khronos.opengles.GL10
import kotlin.math.cos
import kotlin.math.sin

class MainActivity : Activity() {
    private lateinit var title: TextView
    private lateinit var renderer: BlenderRenderer

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = Color.rgb(24, 26, 30)
        window.navigationBarColor = Color.rgb(24, 26, 30)
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(30, 32, 37))
        }
        title = TextView(this).apply {
            text = "BLENDER MOBILE  /  3D VIEWPORT"
            setTextColor(Color.WHITE); textSize = 16f
            setPadding(16, 13, 12, 13)
        }
        root.addView(title)
        renderer = BlenderRenderer()
        val viewport = GLSurfaceView(this).apply {
            setEGLContextClientVersion(2)
            setRenderer(renderer)
            renderMode = GLSurfaceView.RENDERMODE_CONTINUOUSLY
            setOnTouchListener { _, event ->
                when (event.action) {
                    MotionEvent.ACTION_DOWN -> { renderer.touch(event.x, event.y, true); true }
                    MotionEvent.ACTION_MOVE -> { renderer.touch(event.x, event.y, false); true }
                    else -> true
                }
            }
        }
        root.addView(viewport, LinearLayout.LayoutParams(-1, 0, 1f))
        val strip = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
        val scroll = HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            addView(strip)
        }
        fun tool(label: String, action: () -> Unit) {
            strip.addView(Button(this).apply {
                text = label
                isAllCaps = false
                setOnClickListener { action() }
            })
        }
        tool("Add Cube") { renderer.selectPrimitive(0); title.text = "BLENDER MOBILE  /  CUBE ADDED" }
        tool("Add Sphere") { renderer.selectPrimitive(1); title.text = "BLENDER MOBILE  /  UV SPHERE" }
        tool("Rotate") { renderer.rotateStep(); title.text = "BLENDER MOBILE  /  ROTATE MODE" }
        tool("Material") { renderer.nextMaterial(); title.text = "BLENDER MOBILE  /  MATERIAL CHANGED" }
        tool("Reset View") { renderer.reset(); title.text = "BLENDER MOBILE  /  VIEW RESET" }
        tool("Save") {
            getSharedPreferences("blendermobile", MODE_PRIVATE).edit()
                .putInt("primitive", renderer.primitive).putInt("material", renderer.material).apply()
            Toast.makeText(this, "Scene settings saved on this device", Toast.LENGTH_SHORT).show()
        }
        root.addView(scroll)
        setContentView(root)
    }
}

private class BlenderRenderer : GLSurfaceView.Renderer {
    @Volatile var primitive = 0
    @Volatile var material = 0
    @Volatile private var angleX = -18f
    @Volatile private var angleY = 28f
    private var lastX = 0f
    private var lastY = 0f
    private var dragging = false
    private var program = 0
    private var positionHandle = 0
    private var mvpHandle = 0
    private var colorHandle = 0
    private lateinit var cube: FloatBuffer
    private lateinit var sphere: FloatBuffer
    private val projection = FloatArray(16)
    private val view = FloatArray(16)
    private val model = FloatArray(16)
    private val vp = FloatArray(16)
    private val mvp = FloatArray(16)

    fun selectPrimitive(value: Int) { primitive = value }
    fun nextMaterial() { material = (material + 1) % 4 }
    fun rotateStep() { angleY += 35f; angleX -= 12f }
    fun reset() { angleX = -18f; angleY = 28f }
    fun touch(x: Float, y: Float, down: Boolean) {
        if (down || !dragging) { lastX = x; lastY = y; dragging = true; return }
        angleY += (x - lastX) * 0.65f
        angleX += (y - lastY) * 0.65f
        lastX = x; lastY = y
    }

    override fun onSurfaceCreated(gl: GL10?, config: EGLConfig?) {
        GLES20.glClearColor(0.105f, 0.115f, 0.135f, 1f)
        GLES20.glEnable(GLES20.GL_DEPTH_TEST)
        val vertex = "attribute vec3 aPosition; uniform mat4 uMVP; void main(){ gl_Position=uMVP*vec4(aPosition,1.0); }"
        val fragment = "precision mediump float; uniform vec4 uColor; void main(){ gl_FragColor=uColor; }"
        val vs = compile(GLES20.GL_VERTEX_SHADER, vertex)
        val fs = compile(GLES20.GL_FRAGMENT_SHADER, fragment)
        program = GLES20.glCreateProgram().also {
            GLES20.glAttachShader(it, vs); GLES20.glAttachShader(it, fs); GLES20.glLinkProgram(it)
        }
        positionHandle = GLES20.glGetAttribLocation(program, "aPosition")
        mvpHandle = GLES20.glGetUniformLocation(program, "uMVP")
        colorHandle = GLES20.glGetUniformLocation(program, "uColor")
        cube = buffer(cubeVertices())
        sphere = buffer(sphereVertices(18, 24))
    }

    override fun onSurfaceChanged(gl: GL10?, width: Int, height: Int) {
        GLES20.glViewport(0, 0, width, height)
        Matrix.perspectiveM(projection, 0, 45f, width.toFloat() / height.coerceAtLeast(1), 0.1f, 100f)
        Matrix.setLookAtM(view, 0, 0f, 0.3f, 4.7f, 0f, 0f, 0f, 0f, 1f, 0f)
        Matrix.multiplyMM(vp, 0, projection, 0, view, 0)
    }

    override fun onDrawFrame(gl: GL10?) {
        GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT or GLES20.GL_DEPTH_BUFFER_BIT)
        GLES20.glUseProgram(program)
        Matrix.setIdentityM(model, 0)
        Matrix.rotateM(model, 0, angleX, 1f, 0f, 0f)
        Matrix.rotateM(model, 0, angleY, 0f, 1f, 0f)
        Matrix.multiplyMM(mvp, 0, vp, 0, model, 0)
        GLES20.glUniformMatrix4fv(mvpHandle, 1, false, mvp, 0)
        val chosen = if (primitive == 1) sphere else cube
        chosen.position(0)
        GLES20.glEnableVertexAttribArray(positionHandle)
        GLES20.glVertexAttribPointer(positionHandle, 3, GLES20.GL_FLOAT, false, 0, chosen)
        val colors = arrayOf(
            floatArrayOf(0.95f,0.42f,0.13f,1f),
            floatArrayOf(0.12f,0.68f,0.88f,1f),
            floatArrayOf(0.28f,0.78f,0.42f,1f),
            floatArrayOf(0.72f,0.42f,0.92f,1f)
        )
        GLES20.glUniform4fv(colorHandle, 1, colors[material], 0)
        GLES20.glDrawArrays(GLES20.GL_TRIANGLES, 0, chosen.capacity() / 3)
        GLES20.glDisableVertexAttribArray(positionHandle)
    }

    private fun compile(type: Int, source: String): Int {
        val shader = GLES20.glCreateShader(type)
        GLES20.glShaderSource(shader, source); GLES20.glCompileShader(shader)
        val status = IntArray(1); GLES20.glGetShaderiv(shader, GLES20.GL_COMPILE_STATUS, status, 0)
        check(status[0] == GLES20.GL_TRUE) { GLES20.glGetShaderInfoLog(shader) }
        return shader
    }
    private fun buffer(values: FloatArray): FloatBuffer =
        ByteBuffer.allocateDirect(values.size * 4).order(ByteOrder.nativeOrder()).asFloatBuffer().put(values).also { it.position(0) }

    private fun cubeVertices(): FloatArray {
        val p = arrayOf(
            floatArrayOf(-1f,-1f,1f), floatArrayOf(1f,-1f,1f), floatArrayOf(1f,1f,1f), floatArrayOf(-1f,1f,1f),
            floatArrayOf(1f,-1f,-1f), floatArrayOf(-1f,-1f,-1f), floatArrayOf(-1f,1f,-1f), floatArrayOf(1f,1f,-1f)
        )
        val faces = arrayOf(intArrayOf(0,1,2,3), intArrayOf(4,5,6,7), intArrayOf(5,0,3,6), intArrayOf(1,4,7,2), intArrayOf(3,2,7,6), intArrayOf(5,4,1,0))
        val out = ArrayList<Float>(108)
        for (f in faces) for (i in intArrayOf(0,1,2,0,2,3)) for (v in p[f[i]]) out.add(v * 0.85f)
        return out.toFloatArray()
    }
    private fun sphereVertices(stacks: Int, slices: Int): FloatArray {
        val out = ArrayList<Float>()
        fun point(i: Int, j: Int): FloatArray {
            val a = Math.PI * i / stacks
            val b = 2.0 * Math.PI * j / slices
            return floatArrayOf((sin(a)*cos(b)).toFloat()*0.9f, cos(a).toFloat()*0.9f, (sin(a)*sin(b)).toFloat()*0.9f)
        }
        for (i in 0 until stacks) for (j in 0 until slices) {
            val a=point(i,j); val b=point(i+1,j); val c=point(i+1,j+1); val d=point(i,j+1)
            for (v in arrayOf(a,b,c,a,c,d)) for (n in v) out.add(n)
        }
        return out.toFloatArray()
    }
}
