package com.bombayblues.vrprobe;

import android.content.Context;
import android.opengl.GLES20;
import android.opengl.GLSurfaceView;
import android.opengl.GLUtils;
import android.util.DisplayMetrics;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.FloatBuffer;
import java.util.List;

import javax.microedition.khronos.egl.EGLConfig;
import javax.microedition.khronos.opengles.GL10;

/** Renders the home: room + floating panel, per lens, with barrel pre-warp and a gaze dot. */
final class HomeRenderer implements GLSurfaceView.Renderer {
    // Panel size in degrees of view. The bitmap is 2000 x 1300 px.
    private static final float PANEL_W_DEG = 64f;
    private static final float PANEL_H_DEG = PANEL_W_DEG * HomePainter.H / HomePainter.W;
    private static final float PANEL_TOP_DEG = PANEL_H_DEG / 2f - 4f;
    private static final float DEG_PER_Q = 27f;

    private final Context ctx;
    private final DisplayMetrics dm;
    private HomePainter painter;
    private int prog, tex, viewW, viewH;
    private FloatBuffer quad;
    private volatile float rawHeading, pitch, heading0 = Float.NaN;
    private volatile int hover = HomePainter.NONE;
    private volatile boolean recenterAsked;
    private long lastClockCheck;

    HomeRenderer(Context ctx) {
        this.ctx = ctx;
        this.dm = ctx.getResources().getDisplayMetrics();
    }

    List<HomePainter.App> apps() { return painter.apps; }
    int hoverId() { return hover; }
    void recenter() { recenterAsked = true; }

    private volatile boolean poseFixed;

    void fixPose(float yawDeg, float pitchDeg) {
        poseFixed = true;
        heading0 = 0f;
        rawHeading = yawDeg;
        pitch = pitchDeg;
    }

    void setHead(float headingDeg, float pitchDeg) {
        if (poseFixed) return;
        rawHeading = headingDeg;
        pitch = pitchDeg;
        if (Float.isNaN(heading0)) heading0 = headingDeg;
    }

    /** GL thread. */
    private HomePainter.Card pendingCard;

    void setCard(HomePainter.Card card) {
        if (painter == null) { pendingCard = card; return; }
        painter.card = card;
        upload(true);
    }

    private float yaw() {
        float y = rawHeading - heading0;
        while (y > 180) y -= 360;
        while (y < -180) y += 360;
        return y;
    }

    private static final String VS = "attribute vec2 aPos;\nvoid main(){ gl_Position = vec4(aPos, 0.0, 1.0); }\n";

    private static final String FS =
            "precision highp float;\n" +
            "uniform sampler2D uTex;\n" +
            "uniform vec2 uRes;\n" +
            "uniform float uPortrait, uLensOff, uEyeR, uK1, uK2, uYaw, uPitch, uDegPerQ;\n" +
            "uniform vec4 uPanel;\n" +
            "void main(){\n" +
            "  vec2 fc = gl_FragCoord.xy; vec2 res = uRes;\n" +
            "  if (uPortrait > 0.5) { fc = vec2(uRes.y - fc.y, fc.x); res = uRes.yx; }\n" +
            "  vec2 c = res * 0.5; float side = fc.x < c.x ? -1.0 : 1.0;\n" +
            "  vec2 p = (fc - vec2(c.x + side * uLensOff, c.y)) / uEyeR;\n" +
            "  float r2 = dot(p, p);\n" +
            "  if (r2 > 1.0) { gl_FragColor = vec4(0.0, 0.0, 0.0, 1.0); return; }\n" +
            "  if (r2 < 0.00016) { gl_FragColor = vec4(1.0); return; }\n" +
            "  vec2 q = p * (1.0 + uK1 * r2 + uK2 * r2 * r2);\n" +
            "  float yaw = uYaw + q.x * uDegPerQ;\n" +
            "  float pitch = uPitch + q.y * uDegPerQ;\n" +
            "  vec3 col;\n" +
            "  if (pitch >= 0.0) {\n" +
            "    col = mix(vec3(0.075, 0.085, 0.14), vec3(0.025, 0.03, 0.055), clamp(pitch / 70.0, 0.0, 1.0));\n" +
            "  } else {\n" +
            "    col = mix(vec3(0.055, 0.06, 0.09), vec3(0.015, 0.017, 0.025), clamp(-pitch / 70.0, 0.0, 1.0));\n" +
            "    float d = 1.6 / tan(radians(max(-pitch, 0.8)));\n" +
            "    vec2 g = vec2(d * sin(radians(yaw)), d * cos(radians(yaw))) / 1.5;\n" +
            "    vec2 f = abs(fract(g) - 0.5);\n" +
            "    float line = step(0.47, max(f.x, f.y)) * exp(-d * 0.09) * smoothstep(0.6, 2.5, d);\n" +
            "    col += vec3(0.10, 0.14, 0.32) * line;\n" +
            "  }\n" +
            "  float u = (yaw - uPanel.x) / uPanel.z;\n" +
            "  float v = (uPanel.y - pitch) / uPanel.w;\n" +
            "  if (u >= 0.0 && u <= 1.0 && v >= 0.0 && v <= 1.0) {\n" +
            "    vec4 t = texture2D(uTex, vec2(u, v));\n" +
            "    col = col * (1.0 - t.a) + t.rgb;\n" +
            "  }\n" +
            "  gl_FragColor = vec4(col, 1.0);\n" +
            "}\n";

    @Override public void onSurfaceCreated(GL10 unused, EGLConfig config) {
        if (painter == null) {
            painter = new HomePainter(ctx);
            painter.card = pendingCard;
        }
        int[] t = new int[1];
        GLES20.glGenTextures(1, t, 0);
        tex = t[0];
        GLES20.glBindTexture(GLES20.GL_TEXTURE_2D, tex);
        GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_MIN_FILTER, GLES20.GL_LINEAR);
        GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_MAG_FILTER, GLES20.GL_LINEAR);
        GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_WRAP_S, GLES20.GL_CLAMP_TO_EDGE);
        GLES20.glTexParameteri(GLES20.GL_TEXTURE_2D, GLES20.GL_TEXTURE_WRAP_T, GLES20.GL_CLAMP_TO_EDGE);
        upload(true);
        prog = link(VS, FS);
        float[] v = {-1f, -1f, 1f, -1f, -1f, 1f, 1f, 1f};
        quad = ByteBuffer.allocateDirect(v.length * 4).order(ByteOrder.nativeOrder()).asFloatBuffer();
        quad.put(v).position(0);
    }

    private void upload(boolean force) {
        if (painter.refreshIfNeeded(force)) {
            GLES20.glBindTexture(GLES20.GL_TEXTURE_2D, tex);
            GLUtils.texImage2D(GLES20.GL_TEXTURE_2D, 0, painter.bitmap, 0);
        }
    }

    @Override public void onSurfaceChanged(GL10 unused, int width, int height) {
        viewW = width;
        viewH = height;
        GLES20.glViewport(0, 0, width, height);
    }

    @Override public void onDrawFrame(GL10 unused) {
        if (recenterAsked) { heading0 = rawHeading; recenterAsked = false; }
        float yaw = yaw(), pit = pitch;

        // What is the gaze dot on?
        float panelLeft = -PANEL_W_DEG / 2f;
        float px = (yaw - panelLeft) / PANEL_W_DEG * HomePainter.W;
        float py = (PANEL_TOP_DEG - pit) / PANEL_H_DEG * HomePainter.H;
        int h = painter.hitTest(px, py);
        if (h != hover) {
            hover = h;
            painter.hover = h;
            upload(true);
        }
        long now = System.currentTimeMillis();
        if (now - lastClockCheck > 1000) { lastClockCheck = now; upload(false); }

        GLES20.glClearColor(0f, 0f, 0f, 1f);
        GLES20.glClear(GLES20.GL_COLOR_BUFFER_BIT);
        GLES20.glUseProgram(prog);
        boolean portrait = viewH > viewW;
        float longSide = Math.max(viewW, viewH), shortSide = Math.min(viewW, viewH);
        float lensOff = Math.min(31.5f * dm.xdpi / 25.4f, longSide / 4f);
        float eyeR = Math.min(lensOff, shortSide / 2f) * 0.98f;
        GLES20.glUniform2f(GLES20.glGetUniformLocation(prog, "uRes"), viewW, viewH);
        GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uPortrait"), portrait ? 1f : 0f);
        GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uLensOff"), lensOff);
        GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uEyeR"), eyeR);
        GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uK1"), 0.34f);
        GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uK2"), 0.55f);
        GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uYaw"), yaw);
        GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uPitch"), pit);
        GLES20.glUniform1f(GLES20.glGetUniformLocation(prog, "uDegPerQ"), DEG_PER_Q);
        GLES20.glUniform4f(GLES20.glGetUniformLocation(prog, "uPanel"), panelLeft, PANEL_TOP_DEG, PANEL_W_DEG, PANEL_H_DEG);
        GLES20.glActiveTexture(GLES20.GL_TEXTURE0);
        GLES20.glBindTexture(GLES20.GL_TEXTURE_2D, tex);
        GLES20.glUniform1i(GLES20.glGetUniformLocation(prog, "uTex"), 0);
        int aPos = GLES20.glGetAttribLocation(prog, "aPos");
        GLES20.glEnableVertexAttribArray(aPos);
        GLES20.glVertexAttribPointer(aPos, 2, GLES20.GL_FLOAT, false, 0, quad);
        GLES20.glDrawArrays(GLES20.GL_TRIANGLE_STRIP, 0, 4);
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
