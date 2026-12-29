package com.markin.unrealmobile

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
    private lateinit var renderer: WorldRenderer

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.statusBarColor = Color.rgb(18, 24, 34)
        window.navigationBarColor = Color.rgb(18, 24, 34)
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.rgb(23, 29, 40))
        }
        title = TextView(this).apply {
            text = "UNREAL MOBILE  /  WORLD EDITOR"
            setTextColor(Color.WHITE); textSize = 16f
            setPadding(16, 13, 12, 13)
        }
        root.addView(title)
        renderer = WorldRenderer()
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
                text = label; isAllCaps = false
                setOnClickListener { action() }
            })
        }
        tool("Place Actor") { renderer.addActor(); title.text = "UNREAL MOBILE  /  ACTOR PLACED" }
        tool("Landscape") { renderer.toggleGrid(); title.text = "UNREAL MOBILE  /  LANDSCAPE GRID" }
        tool("Lighting") { renderer.toggleLighting(); title.text = "UNREAL MOBILE  /  LIGHTING UPDATED" }
        tool("Blueprints") { renderer.triggerLogic(); title.text = "UNREAL MOBILE  /  LOGIC EVENT FIRED" }
        tool("Play") { renderer.togglePlay(); title.text = if (renderer.playing) "UNREAL MOBILE  /  PLAY PREVIEW" else "UNREAL MOBILE  /  EDIT MODE" }
        tool("Save") {
            getSharedPreferences("unrealmobile", MODE_PRIVATE).edit()
                .putInt("actors", renderer.actorCount).apply()
            Toast.makeText(this, "Level settings saved on this device", Toast.LENGTH_SHORT).show()
        }
        root.addView(scroll)
        setContentView(root)
    }
}

private class WorldRenderer : GLSurfaceView.Renderer {
    @Volatile var actorCount = 3
        private set
    @Volatile var playing = false
        private set
    @Volatile private var showGrid = true
    @Volatile private var bright = true
    @Volatile private var logicPulse = 0
    private var lastX = 0f
    private var lastY = 0f
    private var dragging = false
    private var angleX = -25f
    private var angleY = 25f
    private var program = 0
    private var positionHandle = 0
    private var mvpHandle = 0
    private var colorHandle = 0
    private lateinit var cube: FloatBuffer
    private lateinit var grid: FloatBuffer
    private val projection = FloatArray(16)
    private val view = FloatArray(16)
    private val vp = FloatArray(16)
    private val model = FloatArray(16)
    private val mvp = FloatArray(16)

    fun addActor() { actorCount = (actorCount + 1).coerceAtMost(12) }
    fun toggleGrid() { showGrid = !showGrid }
    fun toggleLighting() { bright = !bright }
    fun triggerLogic() { logicPulse++ ; actorCount = (actorCount + 1).coerceAtMost(12) }
    fun togglePlay() { playing = !playing }
    fun touch(x: Float, y: Float, down: Boolean) {
        if (down || !dragging) { lastX=x; lastY=y; dragging=true; return }
        angleY += (x-lastX)*0.6f; angleX += (y-lastY)*0.6f
        lastX=x; lastY=y
    }

    override fun onSurfaceCreated(gl: GL10?, config: EGLConfig?) {
        GLES20.glClearColor(0.055f,0.075f,0.11f,1f)
        GLES20.glEnable(GLES20.GL_DEPTH_TEST)
        val vertex = "attribute vec3 aPosition; uniform mat4 uMVP; void main(){ gl_Position=uMVP*vec4(aPosition,1.0); }"
        val fragment = "precision mediump float; uniform vec4 uColor; void main(){ gl_FragColor=uColor; }"
        val vs=compile(GLES20.GL_VERTEX_SHADER,vertex)
        val fs=compile(GLES20.GL_FRAGMENT_SHADER,fragment)
        program=GLES20.glCreateProgram().also { GLES20.glAttachShader(it,vs); GLES20.glAttachShader(it,fs); GLES20.glLinkProgram(it) }
        positionHandle=GLES20.glGetAttribLocation(program,"aPosition")
        mvpHandle=GLES20.glGetUniformLocation(program,"uMVP")
        colorHandle=GLES20.glGetUniformLocation(program,"uColor")
        cube=buffer(cubeVertices())
        grid=buffer(gridVertices())
    }

    override fun onSurfaceChanged(gl: GL10?, width: Int, height: Int) {
        GLES20.glViewport(0,0,width,height)
        Matrix.perspectiveM(projection,0,48f,width.toFloat()/height.coerceAtLeast(1),0.1f,100f)
        Matrix.setLookAtM(view,0,0f,2.1f,6.2f,0f,0f,0f,0f,1f,0f)
        Matrix.multiplyMM(vp,0,projection,0,view,0)
    }

    override fun onDrawFrame(gl: GL10?) {
        if (bright) GLES20.glClearColor(0.055f,0.075f,0.11f,1f) else GLES20.glClearColor(0.018f,0.023f,0.035f,1f)
        GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT or GLES20.GL_DEPTH_BUFFER_BIT)
        GLES20.glUseProgram(program)
        Matrix.setIdentityM(model,0)
        Matrix.rotateM(model,0,angleX,1f,0f,0f)
        Matrix.rotateM(model,0,angleY,0f,1f,0f)
        if (showGrid) draw(grid, GLES20.GL_LINES, grid.capacity() / 3, floatArrayOf(0.20f,0.25f,0.32f,1f), model)
        val palette=arrayOf(floatArrayOf(0.15f,0.55f,0.88f,1f),floatArrayOf(0.95f,0.48f,0.16f,1f),floatArrayOf(0.25f,0.72f,0.42f,1f),floatArrayOf(0.65f,0.42f,0.88f,1f))
        for (i in 0 until actorCount) {
            val item=FloatArray(16)
            Matrix.setIdentityM(item,0)
            Matrix.translateM(item,0,((i%4)-1.5f)*0.95f,-0.05f,-(i/4)*0.8f)
            if (playing) Matrix.rotateM(item,0,(System.nanoTime()/30_000_000L%360).toFloat(),0f,1f,0f)
            Matrix.multiplyMM(item,0,model,0,item,0)
            draw(cube,GLES20.GL_TRIANGLES,36,palette[(i+logicPulse)%palette.size],item)
        }
    }

    private fun draw(mesh: FloatBuffer, mode: Int, count: Int, color: FloatArray, transform: FloatArray) {
        Matrix.multiplyMM(mvp,0,vp,0,transform,0)
        GLES20.glUniformMatrix4fv(mvpHandle,1,false,mvp,0)
        GLES20.glUniform4fv(colorHandle,1,color,0)
        mesh.position(0)
        GLES20.glEnableVertexAttribArray(positionHandle)
        GLES20.glVertexAttribPointer(positionHandle,3,GLES20.GL_FLOAT,false,0,mesh)
        GLES20.glDrawArrays(mode,0,count)
        GLES20.glDisableVertexAttribArray(positionHandle)
    }
    private fun compile(type:Int,source:String):Int {
        val s=GLES20.glCreateShader(type); GLES20.glShaderSource(s,source); GLES20.glCompileShader(s)
        val status=IntArray(1); GLES20.glGetShaderiv(s,GLES20.GL_COMPILE_STATUS,status,0)
        check(status[0]==GLES20.GL_TRUE) { GLES20.glGetShaderInfoLog(s) }
        return s
    }
    private fun buffer(v:FloatArray):FloatBuffer=ByteBuffer.allocateDirect(v.size*4).order(ByteOrder.nativeOrder()).asFloatBuffer().put(v).also{it.position(0)}
    private fun cubeVertices():FloatArray {
        val p=arrayOf(floatArrayOf(-0.45f,-0.45f,0.45f),floatArrayOf(0.45f,-0.45f,0.45f),floatArrayOf(0.45f,0.45f,0.45f),floatArrayOf(-0.45f,0.45f,0.45f),floatArrayOf(0.45f,-0.45f,-0.45f),floatArrayOf(-0.45f,-0.45f,-0.45f),floatArrayOf(-0.45f,0.45f,-0.45f),floatArrayOf(0.45f,0.45f,-0.45f))
        val f=arrayOf(intArrayOf(0,1,2,3),intArrayOf(4,5,6,7),intArrayOf(5,0,3,6),intArrayOf(1,4,7,2),intArrayOf(3,2,7,6),intArrayOf(5,4,1,0))
        val out=ArrayList<Float>()
        for(face in f) for(i in intArrayOf(0,1,2,0,2,3)) for(n in p[face[i]]) out.add(n)
        return out.toFloatArray()
    }
    private fun gridVertices():FloatArray {
        val out=ArrayList<Float>()
        for(i in -5..5) {
            val n=i*0.55f
            out.addAll(listOf(n,-0.62f,-2.75f,n,-0.62f,2.75f))
            out.addAll(listOf(-2.75f,-0.62f,n,2.75f,-0.62f,n))
        }
        return out.toFloatArray()
    }
}
