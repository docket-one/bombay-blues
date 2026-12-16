package com.bombayblues.vrprobe;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.util.DisplayMetrics;
import android.view.View;

/**
 * Drawn on top of the OTT app without copying it: black everywhere except a round window
 * under one lens. The OTT video shows through the hole untouched.
 */
final class LensMaskView extends View {
    private final Paint black = new Paint();
    private final Path path = new Path();
    private final float pxPerMm;
    private boolean ottOnLeft = true;
    private android.graphics.Rect windowRect;
    private final Path circle = new Path(), win = new Path(), hole = new Path();

    LensMaskView(Context ctx) {
        super(ctx);
        black.setColor(0xFF000000);
        DisplayMetrics dm = ctx.getResources().getDisplayMetrics();
        pxPerMm = dm.xdpi / 25.4f;
    }

    /** Limit the see-through hole to the app window, so nothing behind it shows inside the lens. */
    void setWindowRect(android.graphics.Rect r) {
        windowRect = r == null ? null : new android.graphics.Rect(r);
        invalidate();
    }

    void setOttOnLeft(boolean left) {
        ottOnLeft = left;
        invalidate();
    }

    @Override protected void onDraw(Canvas c) {
        float w = getWidth(), h = getHeight();
        float lensOff = Math.min(31.5f * pxPerMm, w / 4f);
        float r = Math.min(lensOff, h / 2f) * 0.98f;
        float cx = w / 2f + (ottOnLeft ? -lensOff : lensOff);
        circle.reset();
        circle.addCircle(cx, h / 2f, r, Path.Direction.CW);
        hole.set(circle);
        if (windowRect != null) {
            win.reset();
            win.addRoundRect(new android.graphics.RectF(windowRect), 24, 24, Path.Direction.CW);
            hole.op(circle, win, Path.Op.INTERSECT);
        }
        path.reset();
        path.addRect(0, 0, w, h, Path.Direction.CW);
        path.op(hole, Path.Op.DIFFERENCE);
        c.drawPath(path, black);
    }
}
