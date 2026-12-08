package com.bombayblues.vrprobe;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.Service;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.graphics.ImageFormat;
import android.hardware.camera2.CameraCaptureSession;
import android.hardware.camera2.CameraCharacteristics;
import android.hardware.camera2.CameraDevice;
import android.hardware.camera2.CameraManager;
import android.hardware.camera2.CaptureRequest;
import android.media.Image;
import android.media.ImageReader;
import android.os.Handler;
import android.os.HandlerThread;
import android.os.IBinder;
import android.util.Log;
import java.util.Collections;

/**
 * Day-1 test: keeps the rear camera running from a camera-type foreground service
 * and logs frames per second, so we can see whether frames keep coming while another
 * app (YouTube) is in front. Log tag: CAMTEST.
 */
public class CamTestService extends Service {
    static final String TAG = "CAMTEST";
    HandlerThread thread;
    Handler h;
    CameraDevice cam;
    ImageReader reader;
    int frames;
    long windowStart;

    @Override public int onStartCommand(Intent intent, int flags, int startId) {
        NotificationManager nm = getSystemService(NotificationManager.class);
        nm.createNotificationChannel(new NotificationChannel("camtest", "Camera test", NotificationManager.IMPORTANCE_LOW));
        Notification n = new Notification.Builder(this, "camtest")
                .setSmallIcon(android.R.drawable.ic_menu_camera)
                .setContentTitle("Bombay Blues hand camera test").build();
        startForeground(7, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_CAMERA);
        if (intent != null && intent.getBooleanExtra("stop", false)) { stopSelf(); return START_NOT_STICKY; }
        if (thread == null) {
            thread = new HandlerThread("camtest");
            thread.start();
            h = new Handler(thread.getLooper());
            h.post(this::open);
        }
        return START_NOT_STICKY;
    }

    void open() {
        try {
            CameraManager cm = getSystemService(CameraManager.class);
            String rear = null;
            for (String id : cm.getCameraIdList()) {
                Integer f = cm.getCameraCharacteristics(id).get(CameraCharacteristics.LENS_FACING);
                if (f != null && f == CameraCharacteristics.LENS_FACING_BACK) { rear = id; break; }
            }
            reader = ImageReader.newInstance(640, 480, ImageFormat.YUV_420_888, 3);
            reader.setOnImageAvailableListener(r -> {
                Image img = r.acquireLatestImage();
                if (img != null) img.close();
                frames++;
                long now = System.nanoTime();
                if (windowStart == 0) windowStart = now;
                if (now - windowStart >= 1_000_000_000L) {
                    Log.i(TAG, "fps=" + frames);
                    frames = 0;
                    windowStart = now;
                }
            }, h);
            cm.openCamera(rear, new CameraDevice.StateCallback() {
                @Override public void onOpened(CameraDevice c) { cam = c; Log.i(TAG, "opened"); startSession(); }
                @Override public void onDisconnected(CameraDevice c) { Log.i(TAG, "disconnected"); c.close(); }
                @Override public void onError(CameraDevice c, int e) { Log.i(TAG, "error " + e); c.close(); }
            }, h);
        } catch (Exception e) {
            Log.i(TAG, "open failed: " + e);
        }
    }

    void startSession() {
        try {
            cam.createCaptureSession(Collections.singletonList(reader.getSurface()), new CameraCaptureSession.StateCallback() {
                @Override public void onConfigured(CameraCaptureSession s) {
                    try {
                        CaptureRequest.Builder b = cam.createCaptureRequest(CameraDevice.TEMPLATE_PREVIEW);
                        b.addTarget(reader.getSurface());
                        s.setRepeatingRequest(b.build(), null, h);
                        Log.i(TAG, "streaming");
                    } catch (Exception e) { Log.i(TAG, "request failed: " + e); }
                }
                @Override public void onConfigureFailed(CameraCaptureSession s) { Log.i(TAG, "configure failed"); }
            }, h);
        } catch (Exception e) {
            Log.i(TAG, "session failed: " + e);
        }
    }

    @Override public void onDestroy() {
        if (cam != null) cam.close();
        if (reader != null) reader.close();
        if (thread != null) thread.quitSafely();
        Log.i(TAG, "stopped");
        super.onDestroy();
    }

    @Override public IBinder onBind(Intent i) { return null; }
}
