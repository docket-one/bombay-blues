package com.bombayblues.vrprobe;

import android.content.Context;
import android.graphics.Color;
import android.graphics.SurfaceTexture;
import android.opengl.GLES11Ext;
import android.opengl.GLES20;
import android.opengl.GLSurfaceView;
import android.util.DisplayMetrics;
import android.view.Gravity;
import android.view.Surface;
import android.widget.FrameLayout;
import android.widget.TextView;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.FloatBuffer;
import java.util.concurrent.atomic.AtomicInteger;

import javax.microedition.khronos.egl.EGLConfig;
import javax.microedition.khronos.opengles.GL10;

/** Full-screen VR view: the captured app on a virtual screen, drawn in two lens circles with barrel pre-warp. */
final class MirrorView extends FrameLayout {
    private final GLSurfaceView gl;
    private final TextView stats;
    private final Renderer renderer;
    private final Runnable statsTick;

    MirrorView(Context ctx) {
        super(ctx);
        setBackgroundColor(Color.BLACK);
        DisplayMetrics dm = ctx.getResources().getDisplayMetrics();
        renderer = new Renderer(dm);
        Probe.renderer = renderer;

        gl = new GLSurfaceView(ctx);
        gl.setEGLContextClientVersion(2);
        gl.setRenderer(renderer);
        gl.setRenderMode(GLSurfaceView.RENDERMODE_CONTINUOUSLY);
        addView(gl, new LayoutParams(LayoutParams.MATCH_PARENT, LayoutParams.MATCH_PARENT));

        stats = new TextView(ctx);
        stats.setTextColor(0xFF9FE1CB);
        stats.setTextSize(11);
        stats.setGravity(Gravity.CENTER);
        LayoutParams slp = new LayoutParams(LayoutParams.WRAP_CONTENT, LayoutParams.WRAP_CONTENT, Gravity.BOTTOM | Gravity.CENTER_HORIZONTAL);
        slp.bottomMargin = 12;
        addView(stats, slp);

        setOnClickListener(v -> {
            Probe.stopAll();
            ctx.startActivity(new android.content.Intent(ctx, HomeActivity.class)
                    .addFlags(android.content.Intent.FLAG_ACTIVITY_NEW_TASK | android.content.Intent.FLAG_ACTIVITY_REORDER_TO_FRONT));
        });

        statsTick = new Runnable() {
            long lastT = System.nanoTime();
            @Override public void run() {
                long now = System.nanoTime();
                double secs = (now - lastT) / 1e9;
                lastT = now;
                int in = renderer.framesIn.getAndSet(0);
                int drawn = renderer.framesDrawn.getAndSet(0);
                stats.setText(String.format("app frames in: %.0f/s   drawn: %.0f/s   capture: %s   app size: %dx%d   (tap to stop)",
                        in / secs, drawn / secs, Probe.visibility, Probe.contentW, Probe.contentH));
                postDelayed(this, 1000);
            }
        };
        postDelayed(statsTick, 1000);
    }

    void release() {
        removeCallbacks(statsTick);
        gl.onPause();
        renderer.release();
    }

    static final class Renderer implements GLSurfaceView.Renderer {
        final AtomicInteger framesIn = new AtomicInteger();
        final AtomicInteger framesDrawn = new AtomicInteger();
        private final DisplayMetrics dm;
        private SurfaceTexture st;
        private Surface surface;
        private volatile boolean frameReady;
        private volatile int contentW = 9, contentH = 16;
        private int prog, tex, viewW, viewH;
        private final float[] stMatrix = new float[16];
        private FloatBuffer quad;

        Renderer(DisplayMetrics dm) { this.dm = dm; }

        /** Called on the main thread: resize the capture buffer right away, before the display is resized. */
        void resizeBuffer(int w, int h) {
            if (w <= 0 || h <= 0) return;
            contentW = w;
            contentH = h;
            if (st != null) st.setDefaultBufferSize(w, h);
        }

        void release() {
            if (surface != null) surface.release();
            if (st != null) st.release();
        }

        private static final String VS =
                "attribute vec2 aPos;\n" +
                "void main(){ gl_Position = vec4(aPos, 0.0, 1.0); }\n";

        private static final String FS =
                "#extension GL_OES_EGL_image_external : require\n" +
                "precision highp float;\n" +
                "uniform samplerExternalOES uTex;\n" +
                "uniform vec2 uRes;\n" +
                "uniform float uPortrait;\n" +
                "uniform float uLensOff;\n" +
                "uniform float uEyeR;\n" +
                "uniform float uAspect;\n" +
                "uniform float uScreen;\n" +
                "uniform mat4 uSt;\n" +
                "uniform float uK1;\n" +
                "uniform float uK2;\n" +
                "void main(){\n" +
                "  vec2 fc = gl_FragCoord.xy;\n" +
                "  vec2 res = uRes;\n" +
                "  if (uPortrait > 0.5) { fc = vec2(uRes.y - fc.y, fc.x); res = uRes.yx; }\n" +
                "  vec2 c = res * 0.5;\n" +
                "  float side = fc.x < c.x ? -1.0 : 1.0;\n" +
                "  vec2 lens = vec2(c.x + side * uLensOff, c.y);\n" +
                "  vec2 p = (fc - lens) / uEyeR;\n" +
                "  float r2 = dot(p, p);\n" +
                "  if (r2 > 1.0) { gl_FragColor = vec4(0.0, 0.0, 0.0, 1.0); return; }\n" +
                "  vec2 q = p * (1.0 + uK1 * r2 + uK2 * r2 * r2);\n" +
                "  vec2 halfSize = uAspect >= 1.0 ? vec2(uScreen, uScreen / uAspect) : vec2(uScreen * uAspect, uScreen);\n" +
                "  vec2 s = (q / halfSize) * 0.5 + 0.5;\n" +
                "  if (s.x < 0.0 || s.x > 1.0 || s.y < 0.0 || s.y > 1.0) { gl_FragColor = vec4(0.05, 0.05, 0.06, 1.0); return; }\n" +
                "  vec2 uv = (uSt * vec4(s.x, s.y, 0.0, 1.0)).xy;\n" +
                "  gl_FragColor = texture2D(uTex, uv);\n" +
                "}\n";

        @Override public void onSurfaceCreated(GL10 unused, EGLConfig config) {
            int[] t = new int[1];
            GLES20.glGenTextures(1, t, 0);
            tex = t[0];
            GLES20.glBindTexture(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, tex);
            GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, GLES20.GL_TEXTURE_MIN_FILTER, GLES20.GL_LINEAR);
            GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, GLES20.GL_TEXTURE_MAG_FILTER, GLES20.GL_LINEAR);
            GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, GLES20.GL_TEXTURE_WRAP_S, GLES20.GL_CLAMP_TO_EDGE);
            GLES20.glTexParameteri(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, GLES20.GL_TEXTURE_WRAP_T, GLES20.GL_CLAMP_TO_EDGE);

            st = new SurfaceTexture(tex);
            st.setDefaultBufferSize(contentW > 16 ? contentW : Math.min(dm.widthPixels, dm.heightPixels),
                    contentW > 16 ? contentH : Math.max(dm.widthPixels, dm.heightPixels));
            st.setOnFrameAvailableListener(s -> { frameReady = true; framesIn.incrementAndGet(); });
            surface = new Surface(st);

            prog = link(VS, FS);
            float[] v = {-1f, -1f, 1f, -1f, -1f, 1f, 1f, 1f};
            quad = ByteBuffer.allocateDirect(v.length * 4).order(ByteOrder.nativeOrder()).asFloatBuffer();
            quad.put(v).position(0);

            Probe.main.post(() -> {
                Probe.captureSurface = surface;
                Probe.tryStartCapture(dm);
            });
        }

        @Override public void onSurfaceChanged(GL10 unused, int width, int height) {
            viewW = width;
            viewH = height;
            GLES20.glViewport(0, 0, width, height);
        }

        @Override public void onDrawFrame(GL10 unused) {
            if (frameReady && st != null) {
                frameReady = false;
                st.updateTexImage();
                st.getTransformMatrix(stMatrix);
            }
            GLES20.glClearColor(0f, 0f, 0f, 1f);
            GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT);
            GLES20.glUseProgram(prog);

            boolean portrait = viewH > viewW;
            float longSide = Math.max(viewW, viewH);
            float shortSide = Math.min(viewW, viewH);
            float pxPerMm = dm.xdpi / 25.4f;
            float lensOff = Math.min(31.5f * pxPerMm, longSide / 4f);
            float eyeR = Math.min(lensOff, shortSide / 2f) * 0.98f;

            GLES20.glUniform2f(GLES20.glGetUniformLocation(prog, "uRes"), viewW, viewH);
            GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uPortrait"), portrait ? 1f : 0f);
            GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uLensOff"), lensOff);
            GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uEyeR"), eyeR);
            GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uAspect"), (float) contentW / contentH);
            GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uScreen"), 0.9f);
            GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uK1"), 0.34f);
            GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uK2"), 0.55f);
            GLES20.glUniformMatrix4fv(GLES20.glGetUniformLocation(prog, "uSt"), 1, false, stMatrix, 0);

            GLES20.glActiveTexture(GLES20.GL_TEXTURE0);
            GLES20.glBindTexture(GLES11Ext.GL_TEXTURE_EXTERNAL_OES, tex);
            GLES20.glUniform1i(GLES20.glGetUniformLocation(prog, "uTex"), 0);

            int aPos = GLES20.glGetAttribLocation(prog, "aPos");
            GLES20.glEnableVertexAttribArray(aPos);
            GLES20.glVertexAttribPointer(aPos, 2, GLES20.GL_FLOAT, false, 0, quad);
            GLES20.glDrawArrays(GLES20.GL_TRIANGLE_STRIP, 0, 4);
            framesDrawn.incrementAndGet();
        }

        private static int compile(int type, String src) {
            int s = GLES20.glCreateShader(type);
            GLES20.glShaderSource(s, src);
            GLES20.glCompileShader(s);
            int[] ok = new int[1];
            GLES20.glGetShaderiv(s, GLES20.GL_COMPILE_STATUS, ok, 0);
            if (ok[0] == 0) throw new RuntimeException("shader: " + GLES20.glGetShaderInfoLog(s));
            return s;
        }

        private static int link(String vs, String fs) {
            int p = GLES20.glCreateProgram();
            GLES20.glAttachShader(p, compile(GLES20.GL_VERTEX_SHADER, vs));
            GLES20.glAttachShader(p, compile(GLES20.GL_FRAGMENT_SHADER, fs));
            GLES20.glLinkProgram(p);
            return p;
        }
    }
}
