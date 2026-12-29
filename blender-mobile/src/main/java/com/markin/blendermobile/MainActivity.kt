package com.markin.blendermobile

import android.app.Activity
import android.opengl.GLSurfaceView
import android.os.Bundle
import android.view.Gravity
import android.widget.Button
import android.widget.LinearLayout
import android.widget.TextView
import android.graphics.Color
import android.opengl.GLES20
import android.opengl.Matrix
import java.nio.ByteBuffer
import java.nio.ByteOrder
import java.nio.FloatBuffer
import javax.microedition.khronos.egl.EGLConfig
import javax.microedition.khronos.opengles.GL10

class MainActivity : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val root = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setBackgroundColor(Color.rgb(25,27,31)) }
        val header = TextView(this).apply { text = "BLENDER MOBILE  •  3D WORKSPACE"; setTextColor(Color.WHITE); textSize = 17f; setPadding(18,14,12,14) }
        root.addView(header)
        val viewport = GLSurfaceView(this).apply { setEGLContextClientVersion(2); setRenderer(CubeRenderer()); renderMode = GLSurfaceView.RENDERMODE_CONTINUOUSLY }
        root.addView(viewport, LinearLayout.LayoutParams(-1,0,1f))
        val tools = LinearLayout(this).apply { gravity = Gravity.CENTER; setPadding(6,8,6,8) }
        listOf("Add Cube","Add Sphere","Move","Rotate","Materials","Save").forEach { label ->
            tools.addView(Button(this).apply { text = label; setOnClickListener { header.text = "BLENDER MOBILE  •  $label" } })
        }
        root.addView(tools)
        setContentView(root)
    }
}

private class CubeRenderer : GLSurfaceView.Renderer {
    private val vertices = floatArrayOf(-0.7f,-0.5f,0f, 0.7f,-0.5f,0f, 0f,0.7f,0f)
    private lateinit var buffer: FloatBuffer
    private var program = 0
    override fun onSurfaceCreated(gl: GL10?, config: EGLConfig?) {
        GLES20.glClearColor(0.10f,0.11f,0.13f,1f)
        buffer = ByteBuffer.allocateDirect(vertices.size*4).order(ByteOrder.nativeOrder()).asFloatBuffer().put(vertices).also { it.position(0) }
        val vs = "attribute vec4 vPosition; uniform mat4 uMVP; void main(){ gl_Position=uMVP*vPosition; }"
        val fs = "precision mediump float; void main(){ gl_FragColor=vec4(0.95,0.48,0.16,1.0); }"
        val v = GLES20.glCreateShader(GLES20.GL_VERTEX_SHADER).also { GLES20.glShaderSource(it,vs); GLES20.glCompileShader(it) }
        val f = GLES20.glCreateShader(GLES20.GL_FRAGMENT_SHADER).also { GLES20.glShaderSource(it,fs); GLES20.glCompileShader(it) }
        program = GLES20.glCreateProgram().also { GLES20.glAttachShader(it,v); GLES20.glAttachShader(it,f); GLES20.glLinkProgram(it) }
    }
    override fun onSurfaceChanged(gl: GL10?, width: Int, height: Int) { GLES20.glViewport(0,0,width,height) }
    override fun onDrawFrame(gl: GL10?) {
        GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT or GLES20.GL_DEPTH_BUFFER_BIT)
        GLES20.glUseProgram(program)
        val pos = GLES20.glGetAttribLocation(program,"vPosition")
        GLES20.glEnableVertexAttribArray(pos)
        GLES20.glVertexAttribPointer(pos,3,GLES20.GL_FLOAT,false,0,buffer)
        val mvp = FloatArray(16); Matrix.setIdentityM(mvp,0)
        GLES20.glUniformMatrix4fv(GLES20.glGetUniformLocation(program,"uMVP"),1,false,mvp,0)
        GLES20.glDrawArrays(GLES20.GL_TRIANGLES,0,3)
        GLES20.glDisableVertexAttribArray(pos)
    }
}
