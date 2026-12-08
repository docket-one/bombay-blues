package com.bombayblues.vrprobe;

import android.accessibilityservice.AccessibilityService;
import android.graphics.PixelFormat;
import android.view.WindowManager;
import android.view.accessibility.AccessibilityEvent;

/**
 * Draws the VR view in an accessibility overlay. Android treats this window type as trusted,
 * and it is not part of the captured app, so the capture should not see it (no loop).
 */
public class VrA11yService extends AccessibilityService {
    private MirrorView mirror;
    private LensMaskView mask;

    @Override protected void onServiceConnected() { Probe.a11y = this; }

    @Override public void onAccessibilityEvent(AccessibilityEvent event) {}

    @Override public void onInterrupt() {}

    @Override public void onDestroy() {
        hideMirror();
        hideLensMask();
        Probe.a11y = null;
        super.onDestroy();
    }

    void showMirror() {
        if (mirror != null) return;
        mirror = new MirrorView(this);
        WindowManager.LayoutParams lp = new WindowManager.LayoutParams(
                WindowManager.LayoutParams.MATCH_PARENT,
                WindowManager.LayoutParams.MATCH_PARENT,
                WindowManager.LayoutParams.TYPE_ACCESSIBILITY_OVERLAY,
                WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE
                        | WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN
                        | WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS
                        | WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON,
                PixelFormat.OPAQUE);
        lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS;
        lp.setFitInsetsTypes(0);
        getSystemService(WindowManager.class).addView(mirror, lp);
    }

    final Cinema cinema = new Cinema(this);
    private long volDownAt;

    /** One-eye cinema: see Cinema. */
    void openCinema(String pkg) { cinema.open(pkg); }

    /** In cinema, hold volume-down for a second to leave. Other keys pass through untouched. */
    @Override protected boolean onKeyEvent(android.view.KeyEvent e) {
        if (!cinema.isActive() || e.getKeyCode() != android.view.KeyEvent.KEYCODE_VOLUME_DOWN) return false;
        android.util.Log.i(Probe.TAG, "key " + e);
        boolean down = e.getAction() == android.view.KeyEvent.ACTION_DOWN;
        if (down && e.getRepeatCount() == 0 && (e.getFlags() & android.view.KeyEvent.FLAG_LONG_PRESS) == 0) volDownAt = e.getEventTime();
        boolean held = down && (e.getRepeatCount() > 0 || (e.getFlags() & android.view.KeyEvent.FLAG_LONG_PRESS) != 0)
                && e.getEventTime() - volDownAt > 800;
        if (held) {
            cinema.exit();
            return true;
        }
        return false;
    }

    void showLensMask(boolean ottOnLeft) {
        if (mask == null) {
            mask = new LensMaskView(this);
            WindowManager.LayoutParams lp = new WindowManager.LayoutParams(
                    WindowManager.LayoutParams.MATCH_PARENT,
                    WindowManager.LayoutParams.MATCH_PARENT,
                    WindowManager.LayoutParams.TYPE_ACCESSIBILITY_OVERLAY,
                    WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE
                            | WindowManager.LayoutParams.FLAG_NOT_TOUCHABLE
                            | WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN
                            | WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS,
                    PixelFormat.TRANSLUCENT);
            lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS;
            lp.setFitInsetsTypes(0);
            // Ask for landscape from the top layer, so the phone stays sideways whatever app is behind.
            lp.screenOrientation = android.content.pm.ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE;
            getSystemService(WindowManager.class).addView(mask, lp);
        }
        mask.setOttOnLeft(ottOnLeft);
    }

    void setMaskWindow(android.graphics.Rect r) { if (mask != null) mask.setWindowRect(r); }

    void hideLensMask() {
        if (mask == null) return;
        getSystemService(WindowManager.class).removeView(mask);
        mask = null;
    }

    void hideMirror() {
        if (mirror == null) return;
        mirror.release();
        getSystemService(WindowManager.class).removeView(mirror);
        mirror = null;
    }
}
