package com.bombayblues.vrprobe;

import android.hardware.display.DisplayManager;
import android.hardware.display.VirtualDisplay;
import android.media.projection.MediaProjection;
import android.os.Handler;
import android.os.Looper;
import android.util.DisplayMetrics;
import android.util.Log;
import android.view.Surface;

/** Shared state for the probe. Everything runs in one process, so plain statics are enough for a test build. */
final class Probe {
    static final String TAG = "VRProbe";
    static final Handler main = new Handler(Looper.getMainLooper());

    static volatile VrA11yService a11y;
    static volatile ProjectionService service;
    static volatile MediaProjection projection;
    static volatile VirtualDisplay display;
    static volatile Surface captureSurface;
    static volatile MirrorView.Renderer renderer;

    static volatile String visibility = "waiting";
    static volatile int contentW, contentH;
    static int densityDpi = 320;

    private Probe() {}

    /** Called on the main thread when either the projection or the GL surface becomes ready. */
    static void tryStartCapture(DisplayMetrics dm) {
        if (projection == null || captureSurface == null || display != null) return;
        // Start in portrait (most phone apps); the system then tells us the app's real size.
        int w = Math.min(dm.widthPixels, dm.heightPixels);
        int h = Math.max(dm.widthPixels, dm.heightPixels);
        densityDpi = dm.densityDpi;
        if (renderer != null) renderer.resizeBuffer(w, h);
        display = projection.createVirtualDisplay("vrprobe", w, h, dm.densityDpi,
                DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR, captureSurface, null, main);
        Log.i(TAG, "virtual display created " + w + "x" + h);
    }

    static void onContentResize(int w, int h) {
        contentW = w;
        contentH = h;
        if (w <= 0 || h <= 0) return;
        // Match the capture buffer to the app's shape, then re-attach so the system redraws at the new size.
        if (renderer != null) renderer.resizeBuffer(w, h);
        if (display != null) {
            display.setSurface(null);
            display.resize(w, h, densityDpi);
            display.setSurface(captureSurface);
        }
        Log.i(TAG, "content resized " + w + "x" + h);
    }

    static void stopAll() {
        main.post(() -> {
            if (display != null) { display.release(); display = null; }
            if (projection != null) { MediaProjection p = projection; projection = null; p.stop(); }
            if (a11y != null) a11y.hideMirror();
            if (service != null) service.finish();
            captureSurface = null;
            renderer = null;
            visibility = "stopped";
        });
    }
}
