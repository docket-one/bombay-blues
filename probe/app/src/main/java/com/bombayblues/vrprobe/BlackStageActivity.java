package com.bombayblues.vrprobe;

import android.app.Activity;
import android.content.Intent;
import android.content.pm.ActivityInfo;
import android.graphics.Color;
import android.os.Bundle;
import android.view.Gravity;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.widget.TextView;
import android.widget.Toast;

/**
 * One-eye OTT test: this black screen takes one half, and the OTT app is asked to open
 * in the other half (Android split screen). Nothing is copied, so the OTT video stays visible.
 */
public class BlackStageActivity extends Activity {
    static final String EXTRA_PKG = "pkg";
    private TextView label;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE);
        label = new TextView(this);
        label.setBackgroundColor(Color.BLACK);
        label.setTextColor(0xFF555555);
        label.setTextSize(12);
        label.setGravity(Gravity.CENTER);
        setContentView(label);
        getWindow().getInsetsController().hide(WindowInsets.Type.systemBars());
        getWindow().getInsetsController().setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
        label.setOnClickListener(v -> {
            startActivity(new Intent(this, HomeActivity.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_REORDER_TO_FRONT));
            finish();
        });

        String pkg = getIntent().getStringExtra(EXTRA_PKG);
        if (pkg != null && b == null) {
            label.postDelayed(() -> openAdjacent(pkg), 600);
        }
        updateLabel();
        label.postDelayed(this::updateMask, 800);
    }

    private void openAdjacent(String pkg) {
        Intent launch = getPackageManager().getLaunchIntentForPackage(pkg);
        if (launch == null) {
            Toast.makeText(this, pkg + " is not installed", Toast.LENGTH_LONG).show();
            return;
        }
        launch.addFlags(Intent.FLAG_ACTIVITY_LAUNCH_ADJACENT | Intent.FLAG_ACTIVITY_NEW_TASK);
        startActivity(launch);
        label.postDelayed(this::updateLabel, 1500);
    }

    @Override public void onMultiWindowModeChanged(boolean inMultiWindow) {
        super.onMultiWindowModeChanged(inMultiWindow);
        updateLabel();
        label.postDelayed(this::updateMask, 400);
    }

    /** Our black half tells us where the OTT app is: the other half. Put the round window there. */
    private void updateMask() {
        if (Probe.a11y == null) return;
        if (!isInMultiWindowMode()) { Probe.a11y.hideLensMask(); return; }
        int[] loc = new int[2];
        label.getLocationOnScreen(loc);
        int screenW = getResources().getDisplayMetrics().widthPixels;
        boolean weAreOnLeft = loc[0] + label.getWidth() / 2 < screenW / 2;
        Probe.a11y.showLensMask(!weAreOnLeft);
    }

    @Override protected void onDestroy() {
        if (Probe.a11y != null) Probe.a11y.hideLensMask();
        super.onDestroy();
    }

    private void updateLabel() {
        label.setText(isInMultiWindowMode()
                ? "split screen: ON\n(this half stays black — tap to close)"
                : "split screen: OFF\nIf the OTT app opened full screen, Android refused the split.\nTap to close.");
        label.removeCallbacks(fade);
        label.postDelayed(fade, 5000);
    }

    private final Runnable fade = () -> label.setText("");
}
