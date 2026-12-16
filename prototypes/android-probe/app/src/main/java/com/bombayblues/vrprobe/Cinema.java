package com.bombayblues.vrprobe;

import android.accessibilityservice.AccessibilityService;
import android.accessibilityservice.GestureDescription;
import android.content.Intent;
import android.graphics.Path;
import android.graphics.Rect;
import android.provider.Settings;
import android.util.DisplayMetrics;
import android.util.Log;
import android.view.Surface;
import android.view.accessibility.AccessibilityNodeInfo;
import android.view.accessibility.AccessibilityWindowInfo;

import java.util.List;

/**
 * One-eye cinema on phones with a freeform-window option (Motorola: Recents > Freeform).
 * 1. lock landscape, 2. open the OTT app, 3. Recents > Freeform, 4. drag its window under one lens,
 * 5. black mask with a round hole over that lens. The OTT video is never copied, so it is never blocked.
 */
final class Cinema {
    private static final String TAG = "VRProbe";
    private final VrA11yService s;
    private String pkg;
    private boolean active;
    private int savedAccel = 1, savedUserRot = 0;
    private int attempts;

    Cinema(VrA11yService s) { this.s = s; }

    boolean isActive() { return active; }

    void open(String pkg) {
        this.pkg = pkg;
        active = true;
        attempts = 0;
        Intent launch = s.getPackageManager().getLaunchIntentForPackage(pkg);
        if (launch == null) { active = false; return; }
        lockLandscape();
        s.showLensMask(true);
        launch.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        s.startActivity(launch);
        Probe.main.postDelayed(() -> s.performGlobalAction(AccessibilityService.GLOBAL_ACTION_RECENTS), 2500);
        Probe.main.postDelayed(this::tapFreeform, 3800);
    }

    private void tapFreeform() {
        if (!active) return;
        AccessibilityNodeInfo btn = findById("com.motorola.launcher3:id/action_freeform");
        if (btn != null && btn.isClickable()) {
            btn.performAction(AccessibilityNodeInfo.ACTION_CLICK);
            Log.i(TAG, "freeform: tapped Recents button");
        } else if (btn != null) {
            Rect r = new Rect();
            btn.getBoundsInScreen(r);
            tap(r.centerX(), r.centerY());
            Log.i(TAG, "freeform: tapped Recents button by position");
        } else {
            Log.w(TAG, "freeform: no Freeform button in Recents (not a Motorola launcher?)");
            if (++attempts < 3) { Probe.main.postDelayed(this::tapFreeform, 800); return; }
            exit();
            return;
        }
        Probe.main.postDelayed(this::placeWindow, 1500);
    }

    /** Drag the floating window by its top handle so its centre sits on the left lens. */
    private void placeWindow() {
        if (!active) return;
        Rect w = appWindowBounds();
        if (w == null) { Log.w(TAG, "freeform: window not found"); return; }
        Rect screen = s.getSystemService(android.view.WindowManager.class).getCurrentWindowMetrics().getBounds();
        float[] lens = lensCentre(screen, s.getResources().getDisplayMetrics().xdpi);
        Log.i(TAG, "screen " + screen + " lens centre " + lens[0] + "," + lens[1]);
        float handleX = w.centerX(), handleY = w.top + 30;
        float toX = handleX + (lens[0] - w.centerX());
        float toY = handleY + (lens[1] - w.centerY());
        toY = Math.max(10, toY);
        Log.i(TAG, "freeform window " + w + " -> drag (" + handleX + "," + handleY + ") to (" + toX + "," + toY + ")");
        Path hold = new Path();
        hold.moveTo(handleX, handleY);
        hold.lineTo(handleX + 1, handleY + 1);
        GestureDescription.StrokeDescription press = new GestureDescription.StrokeDescription(hold, 0, 450, true);
        Path move = new Path();
        move.moveTo(handleX + 1, handleY + 1);
        move.lineTo(toX, toY);
        GestureDescription.StrokeDescription drag = press.continueStroke(move, 0, 700, false);
        s.dispatchGesture(new GestureDescription.Builder().addStroke(press).build(), new AccessibilityService.GestureResultCallback() {
            @Override public void onCompleted(GestureDescription g) {
                s.dispatchGesture(new GestureDescription.Builder().addStroke(drag).build(), null, null);
            }
        }, null);
        Probe.main.postDelayed(this::showMask, 1600);
    }

    private void showMask() {
        if (!active) return;
        Rect w = appWindowBounds();
        Log.i(TAG, "freeform window after move " + w);
        s.showLensMask(true);
        s.setMaskWindow(w);
        Probe.main.postDelayed(track, 700);
    }

    /** Keep the window on the lens: apps like Netflix change the window shape when a video starts. */
    private final Runnable track = new Runnable() {
        @Override public void run() {
            if (!active) return;
            Rect w = appWindowBounds();
            if (w != null) {
                s.setMaskWindow(w);
                Rect screen = s.getSystemService(android.view.WindowManager.class).getCurrentWindowMetrics().getBounds();
                float[] lens = lensCentre(screen, s.getResources().getDisplayMetrics().xdpi);
                if (Math.abs(w.centerX() - lens[0]) > 30 || Math.abs(w.centerY() - lens[1]) > 30) {
                    Log.i(TAG, "window drifted to " + w + ", re-centring");
                    placeWindow();
                    return;
                }
            }
            Probe.main.postDelayed(this, 700);
        }
    };

    void exit() {
        active = false;
        Probe.main.removeCallbacks(track);
        s.hideLensMask();
        restoreRotation();
        s.startActivity(new Intent(s, HomeActivity.class)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_REORDER_TO_FRONT));
    }

    static float[] lensCentre(Rect screen, float xdpi) {
        float w = screen.width(), h = screen.height();
        float lensOff = Math.min(31.5f * xdpi / 25.4f, Math.max(w, h) / 4f);
        if (w >= h) return new float[]{w / 2f - lensOff, h / 2f};
        return new float[]{w / 2f, h / 2f - lensOff};
    }

    private Rect appWindowBounds() {
        List<AccessibilityWindowInfo> wins = s.getWindows();
        for (AccessibilityWindowInfo win : wins) {
            if (win.getType() != AccessibilityWindowInfo.TYPE_APPLICATION) continue;
            AccessibilityNodeInfo root = win.getRoot();
            if (root != null && pkg.contentEquals(root.getPackageName())) {
                Rect r = new Rect();
                win.getBoundsInScreen(r);
                return r;
            }
        }
        return null;
    }

    private AccessibilityNodeInfo findById(String id) {
        for (AccessibilityWindowInfo win : s.getWindows()) {
            AccessibilityNodeInfo root = win.getRoot();
            if (root == null) continue;
            List<AccessibilityNodeInfo> hits = root.findAccessibilityNodeInfosByViewId(id);
            if (!hits.isEmpty()) return hits.get(0);
        }
        return null;
    }

    private void tap(float x, float y) {
        Path p = new Path();
        p.moveTo(x, y);
        s.dispatchGesture(new GestureDescription.Builder()
                .addStroke(new GestureDescription.StrokeDescription(p, 0, 60)).build(), null, null);
    }

    private void lockLandscape() {
        if (!Settings.System.canWrite(s)) return;
        savedAccel = Settings.System.getInt(s.getContentResolver(), Settings.System.ACCELEROMETER_ROTATION, 1);
        savedUserRot = Settings.System.getInt(s.getContentResolver(), Settings.System.USER_ROTATION, 0);
        Settings.System.putInt(s.getContentResolver(), Settings.System.ACCELEROMETER_ROTATION, 0);
        Settings.System.putInt(s.getContentResolver(), Settings.System.USER_ROTATION, Surface.ROTATION_90);
    }

    private void restoreRotation() {
        if (!Settings.System.canWrite(s)) return;
        Settings.System.putInt(s.getContentResolver(), Settings.System.USER_ROTATION, savedUserRot);
        Settings.System.putInt(s.getContentResolver(), Settings.System.ACCELEROMETER_ROTATION, savedAccel);
    }
}
