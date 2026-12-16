package com.bombayblues.vrprobe;

import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.pm.ResolveInfo;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.PorterDuff;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.graphics.drawable.Drawable;
import android.net.ConnectivityManager;
import android.net.NetworkCapabilities;
import android.os.BatteryManager;

import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Date;
import java.util.HashSet;
import java.util.List;
import java.util.Locale;
import java.util.Set;

/** Draws the VR home (library panel, dock, cards) into one bitmap that the renderer places in the room. */
final class HomePainter {
    static final int W = 2000, H = 1300;
    static final int NONE = Integer.MIN_VALUE, ID_SETUP = -2, ID_RECENTER = -3, ID_CARD_OK = -10, ID_CARD_CANCEL = -11;

    enum Kind { VR, CINEMA, PHONE_ONLY }

    static final class App {
        final String label, pkg; final Drawable icon; final Kind kind;
        App(String label, String pkg, Drawable icon, Kind kind) { this.label = label; this.pkg = pkg; this.icon = icon; this.kind = kind; }
    }

    static final class Card {
        final String title, body, ok, cancel; final int action; final App app;
        Card(String title, String body, String ok, String cancel, int action, App app) {
            this.title = title; this.body = body; this.ok = ok; this.cancel = cancel; this.action = action; this.app = app;
        }
    }

    private static final Set<String> CINEMA = new HashSet<>(Arrays.asList(
            "com.netflix.mediaclient", "com.amazon.avod.thirdpartyclient", "in.startv.hotstar",
            "com.graymatrix.did", "com.sonyliv", "com.jio.media.ondemand", "com.tv.v18.viola"));
    private static final Set<String> PHONE_ONLY = new HashSet<>(Arrays.asList(
            "com.phonepe.app", "net.one97.paytm", "com.google.android.apps.nbu.paisa.user", "in.org.npci.upiapp",
            "com.sbi.lotusintouch", "com.csam.icici.bank.imobile", "com.snapwork.hdfc", "com.axis.mobile",
            "com.dreamplug.androidapp", "in.amazon.mShop.android.shopping"));
    private static final List<String> PRIORITY = Arrays.asList(
            "com.google.android.youtube", "com.instagram.android", "com.whatsapp", "com.android.chrome",
            "com.netflix.mediaclient", "in.startv.hotstar", "com.amazon.avod.thirdpartyclient",
            "com.google.android.apps.photos", "com.spotify.music", "com.mxtech.videoplayer.ad", "com.phonepe.app",
            "com.google.android.apps.nbu.paisa.user");

    final Bitmap bitmap = Bitmap.createBitmap(W, H, Bitmap.Config.ARGB_8888);
    private final Canvas c = new Canvas(bitmap);
    private final Paint p = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Context ctx;
    final List<App> apps = new ArrayList<>();
    private final List<RectF> hitRects = new ArrayList<>();
    private final List<Integer> hitIds = new ArrayList<>();
    int hover = NONE;
    Card card;
    private String lastClock = "";

    HomePainter(Context ctx) {
        this.ctx = ctx;
        loadApps();
    }

    private void loadApps() {
        PackageManager pm = ctx.getPackageManager();
        Intent main = new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER);
        List<ResolveInfo> all = pm.queryIntentActivities(main, 0);
        List<ResolveInfo> sorted = new ArrayList<>(all);
        sorted.sort((a, b) -> {
            int ia = PRIORITY.indexOf(a.activityInfo.packageName), ib = PRIORITY.indexOf(b.activityInfo.packageName);
            if (ia < 0) ia = 999; if (ib < 0) ib = 999;
            if (ia != ib) return ia - ib;
            return a.loadLabel(pm).toString().compareToIgnoreCase(b.loadLabel(pm).toString());
        });
        Set<String> seen = new HashSet<>();
        for (ResolveInfo ri : sorted) {
            String pkg = ri.activityInfo.packageName;
            if (pkg.equals(ctx.getPackageName()) || !seen.add(pkg)) continue;
            String label = ri.loadLabel(pm).toString();
            Kind kind = CINEMA.contains(pkg) ? Kind.CINEMA
                    : (PHONE_ONLY.contains(pkg) || label.toLowerCase(Locale.ROOT).contains("bank")) ? Kind.PHONE_ONLY : Kind.VR;
            apps.add(new App(label, pkg, ri.loadIcon(pm), kind));
            if (apps.size() == 12) break;
        }
    }

    /** Returns true if the picture changed (clock tick or hover/card change) and needs re-uploading. */
    boolean refreshIfNeeded(boolean force) {
        String clock = new SimpleDateFormat("h:mm", Locale.getDefault()).format(new Date());
        if (!force && clock.equals(lastClock)) return false;
        lastClock = clock;
        draw(clock);
        return true;
    }

    int hitTest(float x, float y) {
        for (int i = hitRects.size() - 1; i >= 0; i--) if (hitRects.get(i).contains(x, y)) return hitIds.get(i);
        return NONE;
    }

    private void hit(RectF r, int id) { hitRects.add(new RectF(r)); hitIds.add(id); }

    private void draw(String clock) {
        c.drawColor(0, PorterDuff.Mode.CLEAR);
        hitRects.clear();
        hitIds.clear();
        boolean cardOpen = card != null;

        // Library panel
        RectF panel = new RectF(0, 0, W, 1080);
        p.setStyle(Paint.Style.FILL);
        p.setColor(0xF01C1F24);
        c.drawRoundRect(panel, 48, 48, p);

        p.setColor(Color.WHITE);
        p.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        p.setTextSize(64);
        c.drawText("Library", 80, 120, p);
        p.setTypeface(Typeface.DEFAULT);
        p.setTextSize(34);
        p.setColor(0xFFA9AFBA);
        String hint = "Look at an app and tap the screen";
        c.drawText(hint, W - 80 - p.measureText(hint), 112, p);

        // Filter pills (visual only for now)
        drawPill(80, 160, "All", true);
        drawPill(230, 160, "VR", false);
        drawPill(370, 160, "One-eye cinema", false);

        // App grid 4 x 3
        float gx = 80, gy = 250, gap = 36;
        float tw = (W - 160 - gap * 3) / 4f, th = (1040 - gy - gap * 2) / 3f;
        for (int i = 0; i < apps.size(); i++) {
            App a = apps.get(i);
            float x = gx + (i % 4) * (tw + gap), y = gy + (i / 4) * (th + gap);
            RectF r = new RectF(x, y, x + tw, y + th);
            boolean hov = !cardOpen && hover == i;
            p.setStyle(Paint.Style.FILL);
            p.setColor(hov ? 0xFF3A404B : 0xFF2A2E35);
            c.drawRoundRect(r, 28, 28, p);
            if (hov) {
                p.setStyle(Paint.Style.STROKE);
                p.setStrokeWidth(6);
                p.setColor(0xFF5B9BFF);
                c.drawRoundRect(r, 28, 28, p);
                p.setStyle(Paint.Style.FILL);
            }
            int is = 110;
            a.icon.setBounds((int) (x + 32), (int) (y + (th - is) / 2f - 10), (int) (x + 32 + is), (int) (y + (th + is) / 2f - 10));
            a.icon.draw(c);
            p.setColor(Color.WHITE);
            p.setTextSize(40);
            String label = ellipsize(a.label, tw - 190);
            c.drawText(label, x + 32 + is + 26, y + th / 2f, p);
            String badge = a.kind == Kind.CINEMA ? "One-eye cinema" : a.kind == Kind.PHONE_ONLY ? "Use on phone" : "VR";
            int badgeBg = a.kind == Kind.CINEMA ? 0xFF4A3A12 : a.kind == Kind.PHONE_ONLY ? 0xFF4A1E1E : 0xFF173A2E;
            int badgeFg = a.kind == Kind.CINEMA ? 0xFFFAC775 : a.kind == Kind.PHONE_ONLY ? 0xFFF09595 : 0xFF9FE1CB;
            p.setTextSize(28);
            float bw = p.measureText(badge) + 32;
            RectF br = new RectF(x + 32 + is + 26, y + th / 2f + 24, x + 32 + is + 26 + bw, y + th / 2f + 70);
            p.setColor(badgeBg);
            c.drawRoundRect(br, 23, 23, p);
            p.setColor(badgeFg);
            c.drawText(badge, br.left + 16, br.bottom - 14, p);
            hit(r, i);
        }

        // Dock (bottom bar)
        RectF dock = new RectF(420, 1120, W - 420, 1260);
        p.setColor(0xF01C1F24);
        c.drawRoundRect(dock, 70, 70, p);
        p.setColor(Color.WHITE);
        p.setTextSize(46);
        c.drawText(clock, dock.left + 60, dock.centerY() + 16, p);
        p.setTextSize(36);
        p.setColor(0xFFA9AFBA);
        String status = (onWifi() ? "Wi-Fi" : "No Wi-Fi") + "   " + battery() + "%";
        c.drawText(status, dock.left + 220, dock.centerY() + 13, p);
        RectF recenter = new RectF(dock.right - 560, dock.top + 25, dock.right - 300, dock.bottom - 25);
        RectF setup = new RectF(dock.right - 280, dock.top + 25, dock.right - 30, dock.bottom - 25);
        drawDockButton(recenter, "Recenter", !cardOpen && hover == ID_RECENTER);
        drawDockButton(setup, "Setup", !cardOpen && hover == ID_SETUP);
        hit(recenter, ID_RECENTER);
        hit(setup, ID_SETUP);

        if (cardOpen) drawCard();
    }

    private void drawCard() {
        p.setStyle(Paint.Style.FILL);
        p.setColor(0xB0000000);
        c.drawRoundRect(new RectF(0, 0, W, 1080), 48, 48, p);
        RectF r = new RectF(460, 200, W - 460, 900);
        p.setColor(0xF2262A31);
        c.drawRoundRect(r, 40, 40, p);
        p.setStyle(Paint.Style.STROKE);
        p.setStrokeWidth(2);
        p.setColor(0x40FFFFFF);
        c.drawRoundRect(r, 40, 40, p);
        p.setStyle(Paint.Style.FILL);

        p.setColor(Color.WHITE);
        p.setTextSize(54);
        p.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        c.drawText(card.title, r.left + 60, r.top + 100, p);
        p.setTypeface(Typeface.DEFAULT);
        p.setTextSize(38);
        float y = r.top + 175;
        for (String line : card.body.split("\n")) {
            boolean ok = line.startsWith("+"), no = line.startsWith("-");
            String text = (ok || no) ? line.substring(1).trim() : line;
            p.setColor(ok ? 0xFF9FE1CB : no ? 0xFFF09595 : 0xFFD8DCE3);
            c.drawText(ellipsize(text, r.width() - 120), r.left + 60, y, p);
            y += 62;
        }
        float bw = card.cancel != null ? (r.width() - 150) / 2f : r.width() - 120;
        RectF okR = new RectF(r.left + 60, r.bottom - 150, r.left + 60 + bw, r.bottom - 60);
        drawCardButton(okR, card.ok, true, hover == ID_CARD_OK);
        hit(okR, ID_CARD_OK);
        if (card.cancel != null) {
            RectF cr = new RectF(okR.right + 30, okR.top, r.right - 60, okR.bottom);
            drawCardButton(cr, card.cancel, false, hover == ID_CARD_CANCEL);
            hit(cr, ID_CARD_CANCEL);
        }
    }

    private void drawPill(float x, float y, String text, boolean active) {
        p.setTextSize(32);
        float w = p.measureText(text) + 56;
        RectF r = new RectF(x, y, x + w, y + 60);
        p.setColor(active ? 0xFFE8EAED : 0xFF2A2E35);
        c.drawRoundRect(r, 30, 30, p);
        p.setColor(active ? 0xFF1C1F24 : 0xFFD8DCE3);
        c.drawText(text, x + 28, y + 41, p);
    }

    private void drawDockButton(RectF r, String text, boolean hov) {
        p.setColor(hov ? 0xFF5B9BFF : 0xFF2E333B);
        c.drawRoundRect(r, r.height() / 2, r.height() / 2, p);
        p.setColor(Color.WHITE);
        p.setTextSize(36);
        c.drawText(text, r.centerX() - p.measureText(text) / 2, r.centerY() + 13, p);
    }

    private void drawCardButton(RectF r, String text, boolean primary, boolean hov) {
        p.setColor(primary ? (hov ? 0xFF7FB2FF : 0xFFE8EAED) : (hov ? 0xFF4A505B : 0xFF353A43));
        c.drawRoundRect(r, r.height() / 2, r.height() / 2, p);
        p.setColor(primary ? 0xFF111317 : Color.WHITE);
        p.setTextSize(40);
        c.drawText(text, r.centerX() - p.measureText(text) / 2, r.centerY() + 14, p);
    }

    private String ellipsize(String s, float max) {
        if (p.measureText(s) <= max) return s;
        while (s.length() > 1 && p.measureText(s + "…") > max) s = s.substring(0, s.length() - 1);
        return s + "…";
    }

    private int battery() {
        return ctx.getSystemService(BatteryManager.class).getIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY);
    }

    private boolean onWifi() {
        ConnectivityManager cm = ctx.getSystemService(ConnectivityManager.class);
        NetworkCapabilities nc = cm.getNetworkCapabilities(cm.getActiveNetwork());
        return nc != null && nc.hasTransport(NetworkCapabilities.TRANSPORT_WIFI);
    }
}
