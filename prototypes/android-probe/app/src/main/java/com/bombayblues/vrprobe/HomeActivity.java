package com.bombayblues.vrprobe;

import android.app.Activity;
import android.content.Intent;
import android.content.SharedPreferences;
import android.hardware.Sensor;
import android.hardware.SensorEvent;
import android.hardware.SensorEventListener;
import android.hardware.SensorManager;
import android.media.projection.MediaProjectionManager;
import android.opengl.GLSurfaceView;
import android.os.Bundle;
import android.os.SystemClock;
import android.view.MotionEvent;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;

/**
 * The Bombay Blues VR home: a floating app library and dock in a dark room, drawn for both lenses.
 * Look at something (white dot) and tap anywhere on the screen to open it. Hold the tap to recenter.
 */
public class HomeActivity extends Activity implements SensorEventListener {
    private static final int REQ_CAPTURE = 9;
    private GLSurfaceView gl;
    private HomeRenderer renderer;
    private SensorManager sensors;
    private long downAt;
    private SharedPreferences prefs;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        prefs = getSharedPreferences("home", MODE_PRIVATE);
        renderer = new HomeRenderer(this);
        gl = new GLSurfaceView(this);
        gl.setEGLContextClientVersion(2);
        gl.setRenderer(renderer);
        gl.setRenderMode(GLSurfaceView.RENDERMODE_CONTINUOUSLY);
        gl.setOnTouchListener((v, e) -> {
            if (e.getAction() == MotionEvent.ACTION_DOWN) downAt = SystemClock.uptimeMillis();
            if (e.getAction() == MotionEvent.ACTION_UP) {
                if (SystemClock.uptimeMillis() - downAt > 700) renderer.recenter();
                else onSelect(renderer.hoverId());
            }
            return true;
        });
        setContentView(gl);
        sensors = getSystemService(SensorManager.class);
        // Test-only: a fixed head direction for screenshots taken while the phone lies on a desk.
        if (getIntent().hasExtra("pose_pitch")) {
            renderer.fixPose(getIntent().getFloatExtra("pose_yaw", 0f), getIntent().getFloatExtra("pose_pitch", 0f));
        }

        if (!prefs.getBoolean("seen_intro", false)) {
            showCard(new HomePainter.Card("Almost everything works",
                    "+ YouTube, Instagram, WhatsApp, your videos: full VR\n" +
                    "+ Netflix, Prime, Hotstar: one-eye cinema\n" +
                    "- Bank and UPI apps: take the phone out\n" +
                    "Look at a button and tap the screen to choose.",
                    "Got it", null, A_INTRO, null));
        }
    }

    @Override protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        if (intent.hasExtra("pose_pitch")) {
            renderer.fixPose(intent.getFloatExtra("pose_yaw", 0f), intent.getFloatExtra("pose_pitch", 0f));
        }
        // Test-only: start one-eye cinema for any package (lets us check placement with a non-blocked app).
        if (intent.hasExtra("cinema_pkg") && Probe.a11y != null) Probe.a11y.openCinema(intent.getStringExtra("cinema_pkg"));
        // Day-1 test: start the hand-camera service while this screen is visible.
        if (intent.hasExtra("camtest")) {
            startForegroundService(new Intent(this, CamTestService.class).putExtra("stop", !intent.getBooleanExtra("camtest", true)));
        }
    }

    @Override protected void onResume() {
        super.onResume();
        getWindow().getInsetsController().hide(WindowInsets.Type.systemBars());
        getWindow().getInsetsController().setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
        Sensor rv = sensors.getDefaultSensor(Sensor.TYPE_GAME_ROTATION_VECTOR);
        if (rv != null) sensors.registerListener(this, rv, SensorManager.SENSOR_DELAY_GAME);
        gl.onResume();
        if (Probe.a11y == null && prefs.getBoolean("seen_intro", false)) {
            showCard(new HomePainter.Card("Finish setup",
                    "Bombay Blues needs its Accessibility switch\nto show your apps in VR.\nTake the phone out for this one step.",
                    "Open setup", "Later", A_SETUP, null));
        }
    }

    @Override protected void onPause() {
        sensors.unregisterListener(this);
        gl.onPause();
        super.onPause();
    }

    // Card actions
    private static final int A_INTRO = 1, A_SETUP = 2, A_MIRROR = 3, A_PHONE = 4;
    private HomePainter.Card shownCard;

    private void showCard(HomePainter.Card card) {
        shownCard = card;
        gl.queueEvent(() -> renderer.setCard(card));
    }

    private void onSelect(int id) {
        if (shownCard != null) {
            if (id == HomePainter.ID_CARD_OK) onCardOk(shownCard);
            else if (id == HomePainter.ID_CARD_CANCEL) showCard(null);
            return;
        }
        if (id == HomePainter.ID_RECENTER) { renderer.recenter(); return; }
        if (id == HomePainter.ID_SETUP) { startActivity(new Intent(this, MainActivity.class)); return; }
        if (id < 0 || id >= renderer.apps().size()) return;
        HomePainter.App app = renderer.apps().get(id);
        switch (app.kind) {
            case CINEMA:
                if (Probe.a11y != null) Probe.a11y.openCinema(app.pkg);
                else startActivity(new Intent(this, BlackStageActivity.class).putExtra(BlackStageActivity.EXTRA_PKG, app.pkg));
                break;
            case PHONE_ONLY:
                showCard(new HomePainter.Card(app.label + " stays on your phone",
                        "Payment and bank apps block screen sharing,\nso they show black in VR.\nTake the phone out to use " + app.label + ".",
                        "OK", null, A_PHONE, app));
                break;
            default:
                showCard(new HomePainter.Card("Open " + app.label + " in VR",
                        "Next, Android asks what to share.\nChoose \"Share one app\", then pick " + app.label + ".\nTake the phone out for this step.",
                        "Continue", "Cancel", A_MIRROR, app));
        }
    }

    private void onCardOk(HomePainter.Card card) {
        showCard(null);
        if (card.action == A_INTRO) prefs.edit().putBoolean("seen_intro", true).apply();
        if (card.action == A_SETUP) startActivity(new Intent(this, MainActivity.class));
        if (card.action == A_MIRROR) {
            MediaProjectionManager mpm = getSystemService(MediaProjectionManager.class);
            startActivityForResult(mpm.createScreenCaptureIntent(), REQ_CAPTURE);
        }
    }

    @Override protected void onActivityResult(int req, int result, Intent data) {
        super.onActivityResult(req, result, data);
        if (req != REQ_CAPTURE || result != RESULT_OK || data == null) return;
        startForegroundService(new Intent(this, ProjectionService.class)
                .putExtra(ProjectionService.EXTRA_CODE, result)
                .putExtra(ProjectionService.EXTRA_DATA, data));
    }

    // Head tracking: where the back of the phone points = where you look.
    private final float[] rot = new float[9];

    @Override public void onSensorChanged(SensorEvent e) {
        SensorManager.getRotationMatrixFromVector(rot, e.values);
        float fx = -rot[2], fy = -rot[5], fz = -rot[8];
        float heading = (float) Math.toDegrees(Math.atan2(fx, fy));
        float pitch = (float) Math.toDegrees(Math.asin(Math.max(-1f, Math.min(1f, fz))));
        renderer.setHead(heading, pitch);
    }

    @Override public void onAccuracyChanged(Sensor sensor, int accuracy) {}
}
