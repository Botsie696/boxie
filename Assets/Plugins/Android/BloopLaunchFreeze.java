package com.bloop.launchfreeze;

import android.animation.ObjectAnimator;
import android.animation.AnimatorSet;
import android.animation.TimeAnimator;
import android.graphics.LinearGradient;
import android.graphics.RectF;
import android.graphics.Shader;
import android.app.Activity;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Path;
import android.os.SystemClock;
import android.view.View;
import android.view.ViewGroup;
import android.view.ViewParent;
import android.view.animation.PathInterpolator;
import android.widget.FrameLayout;
import android.widget.ImageView;

import java.nio.ByteBuffer;
import java.util.Random;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;

/**
 * Bloop (2026-12-08): Android twin of Plugins/iOS/BloopLaunchFreeze.mm (LaunchFreeze.cs).
 * Unity's game thread can be blocked for seconds while a scene switches on and the phone compiles its graphics for the
 * first time. Android draws its own views on the UI thread, which Unity does not block: a picture of the last Unity frame
 * laid over the game here keeps zooming smoothly (and, for the first launch, hearts float up and loading dots bounce)
 * however long Unity is busy. Unity takes it away with hide() once its own frames run smoothly again.
 */
public final class BloopLaunchFreeze {
    private static FrameLayout sRoot;
    private static Bitmap sBitmap;

    private BloopLaunchFreeze() { }

    /**
     * rgba: w x h RGBA32 pixels, rows bottom-up (Unity's texture layout). Zooms to zoomTo over seconds about (ax, ay)
     * (0..1 of the view, (0, 0) = top-left). deco 1 = the splash's floating hearts, sparkles and loading dots.
     * True once the picture is on screen.
     */
    public static boolean show(final Activity activity, final byte[] rgba, final int w, final int h, final float zoomTo,
                               final float seconds, final float ax, final float ay, final int deco) {
        if (activity == null || rgba == null || w <= 0 || h <= 0 || rgba.length < w * h * 4) return false;
        final Bitmap bmp;
        try {
            final int stride = w * 4;
            final byte[] flipped = new byte[stride * h];   // Android wants the top row first
            for (int y = 0; y < h; y++) System.arraycopy(rgba, (h - 1 - y) * stride, flipped, y * stride, stride);
            bmp = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888);
            bmp.copyPixelsFromBuffer(ByteBuffer.wrap(flipped));
        } catch (Throwable t) {
            return false;
        }
        final boolean[] ok = { false };
        final CountDownLatch done = new CountDownLatch(1);
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try {
                    removeNow();
                    FrameLayout root = new FrameLayout(activity);
                    root.setClickable(true);   // taps wait for the game, as under Unity's own curtain
                    final ImageView img = new ImageView(activity);
                    img.setScaleType(ImageView.ScaleType.FIT_XY);
                    img.setImageBitmap(bmp);
                    root.addView(img, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
                    if (deco != 0) {
                        DecoView dv = new DecoView(activity);
                        sDeco = dv;
                        dv.setAlpha(0f);
                        root.addView(dv, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
                        dv.animate().alpha(1f).setDuration(350).start();
                    }
                    final float px = Math.max(0f, Math.min(1f, ax)), py = Math.max(0f, Math.min(1f, ay));
                    img.addOnLayoutChangeListener(new View.OnLayoutChangeListener() {
                        @Override public void onLayoutChange(View v, int l, int t, int r, int b, int ol, int ot, int or, int ob) {
                            v.setPivotX(px * (r - l));
                            v.setPivotY(py * (b - t));
                        }
                    });
                    activity.addContentView(root, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT));
                    float to = Math.max(1f, zoomTo);
                    long ms = (long) (Math.max(0.1f, seconds) * 1000f);
                    final PathInterpolator ease = new PathInterpolator(0.22f, 0.6f, 0.35f, 1f);   // the same curve as LaunchFreeze.ZoomAt
                    final float zoomTo = to, zoomMs = ms;
                    final boolean breathe = deco != 0;
                    // 12-08: one clock for the zoom and (with the decorations) a gentle breathing on top, so it never rests
                    TimeAnimator clock = new TimeAnimator();
                    clock.setTimeListener(new TimeAnimator.TimeListener() {
                        @Override public void onTimeUpdate(TimeAnimator a, long total, long dt) {
                            float k = Math.min(1f, total / zoomMs);
                            float s = 1f + (zoomTo - 1f) * ease.getInterpolation(k);
                            if (breathe) s += 0.022f * (0.5f - 0.5f * (float) Math.cos(total / 2300.0 * 2.0 * Math.PI));
                            img.setScaleX(s);
                            img.setScaleY(s);
                        }
                    });
                    clock.start();
                    root.setTag(clock);   // stopped with its own picture (detach)
                    sRoot = root;
                    sBitmap = bmp;
                    ok[0] = true;
                } catch (Throwable t) {
                    removeNow();
                } finally {
                    done.countDown();
                }
            }
        });
        try { done.await(400, TimeUnit.MILLISECONDS); } catch (InterruptedException ignored) { }
        return ok[0];
    }

    /** Dissolves the picture (and its decorations) over seconds; 0 = at once. */
    public static void hide(final Activity activity, final float seconds) {
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                final FrameLayout root = sRoot;
                final Bitmap bmp = sBitmap;
                sRoot = null;
                sBitmap = null;
                if (root == null) return;
                root.setClickable(false);
                if (sDeco != null) sDeco.finish();   // the loading bar runs to the end as the picture fades
                sDeco = null;
                if (seconds <= 0.01f) { detach(root, bmp); return; }
                root.animate().alpha(0f).setDuration((long) (seconds * 1000f)).withEndAction(new Runnable() {
                    @Override public void run() { detach(root, bmp); }
                }).start();
            }
        });
    }

    private static void removeNow() {
        FrameLayout root = sRoot;
        Bitmap bmp = sBitmap;
        sRoot = null;
        sBitmap = null;
        sDeco = null;
        if (root != null) detach(root, bmp);
    }

    private static DecoView sDeco;

    private static void detach(FrameLayout root, Bitmap bmp) {
        Object clock = root.getTag();
        if (clock instanceof TimeAnimator) ((TimeAnimator) clock).cancel();
        root.setTag(null);
        ViewParent p = root.getParent();
        if (p instanceof ViewGroup) ((ViewGroup) p).removeView(root);
        if (bmp != null && !bmp.isRecycled()) bmp.recycle();
    }

    /** The first launch's life over the held logo: candy hearts floating up, twinkles, three bouncing loading dots. */
    private static final class DecoView extends View {
        private static final int[] CANDY = {
            Color.rgb(255, 122, 180), Color.rgb(255, 214, 92), Color.rgb(110, 220, 255), Color.rgb(140, 236, 160), Color.rgb(205, 150, 255)
        };
        private static final int HEARTS = 16, TWINKLES = 14;
        private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Paint shadow = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Path heart = new Path(), star = new Path();
        private final float[] hx = new float[HEARTS], hSpeed = new float[HEARTS], hSize = new float[HEARTS], hPhase = new float[HEARTS], hDelay = new float[HEARTS];
        private final int[] hColor = new int[HEARTS];
        private final float[] tx = new float[TWINKLES], ty = new float[TWINKLES], tPeriod = new float[TWINKLES], tPhase = new float[TWINKLES], tSize = new float[TWINKLES];
        private final long born = SystemClock.uptimeMillis();
        private final float dp;
        private final Paint bar = new Paint(Paint.ANTI_ALIAS_FLAG), glow = new Paint(Paint.ANTI_ALIAS_FLAG), line = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final RectF rect = new RectF();
        private final Path clip = new Path();
        private static final float[] BAR_T = { 0f, 1.92f, 5.28f, 10.08f, 15.84f, 24f };
        private static final float[] BAR_V = { 0.05f, 0.38f, 0.64f, 0.80f, 0.90f, 0.96f };
        private volatile long doneAt = -1;
        private float shownAtDone = -1f;

        void finish() { if (doneAt < 0) doneAt = SystemClock.uptimeMillis(); }

        private float progress(float t) {
            if (t >= BAR_T[BAR_T.length - 1]) return BAR_V[BAR_V.length - 1];
            for (int i = 1; i < BAR_T.length; i++) if (t < BAR_T[i]) {
                float k = (t - BAR_T[i - 1]) / (BAR_T[i] - BAR_T[i - 1]);
                k = k * k * (3f - 2f * k);
                return BAR_V[i - 1] + (BAR_V[i] - BAR_V[i - 1]) * k;
            }
            return BAR_V[BAR_V.length - 1];
        }

        DecoView(Activity a) {
            super(a);
            dp = a.getResources().getDisplayMetrics().density;
            Random r = new Random(20261208);
            for (int i = 0; i < HEARTS; i++) {
                hx[i] = 0.06f + 0.88f * r.nextFloat();
                hSpeed[i] = 0.10f + 0.08f * r.nextFloat();          // screen heights a second
                hSize[i] = (14f + 18f * r.nextFloat());
                hPhase[i] = r.nextFloat() * 6.28f;
                hDelay[i] = r.nextFloat() * 9f;
                hColor[i] = CANDY[i % CANDY.length];
            }
            for (int i = 0; i < TWINKLES; i++) {
                tx[i] = 0.05f + 0.9f * r.nextFloat();
                ty[i] = 0.08f + 0.78f * r.nextFloat();
                tPeriod[i] = 1.1f + 1.2f * r.nextFloat();
                tPhase[i] = r.nextFloat();
                tSize[i] = 7f + 9f * r.nextFloat();
            }
            // unit heart and four-point star, (0, 0)..(1, 1), y down
            heart.moveTo(0.5f, 0.92f);
            heart.cubicTo(0.18f, 0.70f, 0.02f, 0.50f, 0.02f, 0.32f);
            heart.cubicTo(0.02f, 0.14f, 0.16f, 0.04f, 0.30f, 0.04f);
            heart.cubicTo(0.40f, 0.04f, 0.47f, 0.10f, 0.50f, 0.18f);
            heart.cubicTo(0.53f, 0.10f, 0.60f, 0.04f, 0.70f, 0.04f);
            heart.cubicTo(0.84f, 0.04f, 0.98f, 0.14f, 0.98f, 0.32f);
            heart.cubicTo(0.98f, 0.50f, 0.82f, 0.70f, 0.50f, 0.92f);
            heart.close();
            star.moveTo(0.5f, 0f);
            star.quadTo(0.58f, 0.42f, 1f, 0.5f);
            star.quadTo(0.58f, 0.58f, 0.5f, 1f);
            star.quadTo(0.42f, 0.58f, 0f, 0.5f);
            star.quadTo(0.42f, 0.42f, 0.5f, 0f);
            star.close();
            shadow.setColor(Color.argb(70, 0, 0, 20));
        }

        @Override protected void onDraw(Canvas c) {
            super.onDraw(c);
            float w = getWidth(), h = getHeight();
            if (w <= 0 || h <= 0) { postInvalidateOnAnimation(); return; }
            float t = (SystemClock.uptimeMillis() - born) / 1000f;

            // 12-08: a soft shine sweeping across the picture every 3.4 s
            float sk = ((t - 0.6f) % 3.4f) / 1.5f;
            if (t > 0.6f && sk >= 0f && sk <= 1f) {
                float e = sk * sk * (3f - 2f * sk);
                float cx = -w * 0.4f + e * w * 1.8f, bw = w * 0.32f;
                glow.setShader(new LinearGradient(cx - bw * 0.5f, 0, cx + bw * 0.5f, 0,
                    new int[] { Color.argb(0, 255, 255, 255), Color.argb(51, 255, 255, 255), Color.argb(0, 255, 255, 255) },
                    null, Shader.TileMode.CLAMP));
                c.save();
                c.rotate(18f, cx, h * 0.5f);
                c.drawRect(cx - bw * 0.5f, -h * 0.3f, cx + bw * 0.5f, h * 1.3f, glow);
                c.restore();
            }

            // hearts: rise from below the screen, sway, fade near the top
            for (int i = 0; i < HEARTS; i++) {
                float life = t - hDelay[i] * 0.35f;
                if (life < 0f) continue;
                float cycle = 1.25f / hSpeed[i];
                float k = (life % cycle) / cycle;                       // 0 bottom .. 1 top
                float y = h * (1.08f - 1.2f * k);
                float x = w * hx[i] + (float) Math.sin(t * 1.6f + hPhase[i]) * 14f * dp;
                float s = hSize[i] * dp * (0.85f + 0.15f * (float) Math.sin(t * 3f + hPhase[i]));
                int alpha = (int) (235 * Math.min(1f, Math.min(k * 6f, (1f - k) * 2.2f)));
                if (alpha <= 0) continue;
                paint.setColor(hColor[i]);
                paint.setAlpha(alpha);
                c.save();
                c.translate(x - s * 0.5f, y - s * 0.5f);
                c.rotate((float) Math.sin(t * 1.3f + hPhase[i]) * 14f, s * 0.5f, s * 0.5f);
                c.scale(s, s);
                c.drawPath(heart, paint);
                c.restore();
            }

            // twinkles: grow and shrink in place
            for (int i = 0; i < TWINKLES; i++) {
                float k = ((t / tPeriod[i]) + tPhase[i]) % 1f;
                float pulse = (float) Math.sin(k * Math.PI);
                float s = tSize[i] * dp * pulse;
                if (s < 0.5f) continue;
                paint.setColor(Color.WHITE);
                paint.setAlpha((int) (230 * pulse));
                c.save();
                c.translate(w * tx[i] - s * 0.5f, h * ty[i] - s * 0.5f);
                c.scale(s, s);
                c.drawPath(star, paint);
                c.restore();
            }

            // three loading dots bouncing in turn, low in the screen
            float r = 7f * dp, gap = 26f * dp, baseY = h * 0.87f;
            for (int i = 0; i < 3; i++) {
                float k = ((t * 1.15f) - i * 0.16f) % 1f;
                if (k < 0f) k += 1f;
                float hop = k < 0.5f ? (float) Math.sin(k * 2f * Math.PI) : 0f;   // up and down in the first half
                float squash = k >= 0.5f && k < 0.58f ? 0.82f : 1f;
                float cx = w * 0.5f + (i - 1) * gap, cy = baseY - hop * 16f * dp;
                c.drawOval(cx - r, baseY + r * 0.55f, cx + r, baseY + r * 0.95f, shadow);
                paint.setColor(CANDY[(i * 2) % CANDY.length]);
                paint.setAlpha(255);
                c.drawOval(cx - r / squash * 1f, cy - r * squash, cx + r / squash, cy + r * squash, paint);
            }
            // 12-08: a candy loading bar that keeps filling, above the dots
            float barW = Math.min(w * 0.56f, 300f * dp), barH = 12f * dp, bx = (w - barW) * 0.5f, by = h * 0.815f - barH * 0.5f;
            float p = progress(t);
            if (doneAt >= 0) {
                if (shownAtDone < 0f) shownAtDone = p;
                float k = Math.min(1f, (SystemClock.uptimeMillis() - doneAt) / 200f);
                p = shownAtDone + (1f - shownAtDone) * k;
            }
            rect.set(bx, by, bx + barW, by + barH);
            line.setStyle(Paint.Style.FILL);
            line.setColor(Color.argb(90, 13, 15, 51));
            c.drawRoundRect(rect, barH * 0.5f, barH * 0.5f, line);
            clip.reset();
            clip.addRoundRect(rect, barH * 0.5f, barH * 0.5f, Path.Direction.CW);
            c.save();
            c.clipPath(clip);
            bar.setShader(new LinearGradient(bx, 0, bx + barW, 0, new int[] { CANDY[0], CANDY[2], CANDY[4] }, null, Shader.TileMode.CLAMP));
            c.drawRoundRect(bx, by, bx + Math.max(barH, barW * p), by + barH, barH * 0.5f, barH * 0.5f, bar);
            float gk = (t % 1.6f) / 0.9f;
            if (gk <= 1f) {
                float gx = bx - 30f * dp + gk * (barW + 60f * dp), gw = 46f * dp;
                glow.setShader(new LinearGradient(gx - gw * 0.5f, 0, gx + gw * 0.5f, 0,
                    new int[] { Color.argb(0, 255, 255, 255), Color.argb(178, 255, 255, 255), Color.argb(0, 255, 255, 255) },
                    null, Shader.TileMode.CLAMP));
                c.drawRect(gx - gw * 0.5f, by, gx + gw * 0.5f, by + barH, glow);
            }
            c.restore();
            line.setStyle(Paint.Style.STROKE);
            line.setStrokeWidth(1.5f * dp);
            line.setColor(Color.argb(140, 255, 255, 255));
            c.drawRoundRect(rect, barH * 0.5f, barH * 0.5f, line);

            postInvalidateOnAnimation();
        }
    }
}
