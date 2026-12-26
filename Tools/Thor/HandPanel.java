package io.notmurkk.dual;

import android.app.Activity;
import android.app.Presentation;
import android.content.Context;
import android.graphics.*;
import android.hardware.display.DisplayManager;
import android.os.*;
import android.view.*;
import java.util.ArrayDeque;


// All events are delivered inside this Activity. No system input or capture permissions.
public final class HandPanel {
    private static volatile HandPanel live;
    private final Activity host;
    private Presentation panel;
    private volatile Board board;
    private long retryAfter;
    private final Handler ui = new Handler(Looper.getMainLooper());
    private Press pendingPress;

    private HandPanel(Activity a) { host = a; }

    public static void close(final Activity a) {
        a.runOnUiThread(() -> {
            if (live != null && live.host == a) { live.release(); live = null; }
        });
    }

    public static void render(final Activity a) {
        a.runOnUiThread(() -> {
            if (a.isFinishing() || a.isDestroyed()) { close(a); return; }
            if (live == null || live.host != a) {
                if (live != null) live.release();
                live = new HandPanel(a);
            }
            try { live.refresh(); }
            catch (RuntimeException ex) { live.fail(ex); }
        });
    }

    // UI thread publishes a fresh input queue and epoch together on surface changes.
    private static final class Session {
        final Board board;
        final int generation;
        final ArrayDeque<Integer> events = new ArrayDeque<>();
        Session(Board b, int epoch) { board = b; generation = epoch; }
    }
    private static volatile Session current = new Session(null, 0);
    public static int generation() { return current.generation; }
    public static int poll() {
        Session s = current;
        if (s.board == null) return -1;
        synchronized (s.events) {
            if (s != current) return -1;
            Integer e = s.events.pollFirst();
            return e == null ? 0 : e;
        }
    }
    public static void frame(java.nio.ByteBuffer data,int width,int height) {
        Session s = current;
        if (s.board != null) s.board.present(s, data, width, height);
    }
    public static void tap(Activity a, float u, float v) { press(a, u, v, 68); }
    public static void hold(Activity a, float u, float v) { press(a, u, v, 670); }

    private static void press(Activity a, float u, float v, long duration) {
        Session session = current;
        if (session.board == null) return;
        a.runOnUiThread(() -> {
            HandPanel owner = live;
            if (owner == null || owner.host != a || current != session || owner.board != session.board) return;
            SurfaceView target = surface(a.getWindow().getDecorView());
            if (target == null) return;
            owner.cancelPendingPress();
            owner.new Press(session, target, u, v).start(duration);
        });
    }

    private void cancelPendingPress() {
        if (pendingPress != null) pendingPress.finish(false);
    }

    // The presentation is deliberately non-focusable. Watch the Activity's
    // upper window and its surface for the entire synthetic gesture.
    private final class Press implements Runnable, ViewTreeObserver.OnWindowFocusChangeListener,
            SurfaceHolder.Callback {
        final Session session;
        final SurfaceView target;
        final ViewTreeObserver observer;
        final float x, y;
        final long down = SystemClock.uptimeMillis();

        Press(Session session, SurfaceView target, float u, float v) {
            this.session = session;
            this.target = target;
            observer = target.getViewTreeObserver();
            int[] origin = new int[2];
            target.getLocationInWindow(origin);
            x = origin[0] + u * target.getWidth();
            y = origin[1] + v * target.getHeight();
        }

        private boolean valid() {
            return live == HandPanel.this && current == session && board == session.board &&
                    !host.isFinishing() && !host.isDestroyed() && host.hasWindowFocus() &&
                    target.isShown() && target.hasWindowFocus() && target.getHolder().getSurface().isValid();
        }
        void start(long duration) {
            if (!valid() || !observer.isAlive()) return;
            pendingPress = this;
            observer.addOnWindowFocusChangeListener(this);
            target.getHolder().addCallback(this);
            send(host, down, MotionEvent.ACTION_DOWN, x, y);
            if (pendingPress == this && !ui.postAtTime(this, down + duration)) finish(false);
        }
        void finish(boolean release) {
            if (pendingPress != this) return;
            pendingPress = null;
            ui.removeCallbacks(this);
            if (observer.isAlive()) observer.removeOnWindowFocusChangeListener(this);
            target.getHolder().removeCallback(this);
            send(host, down, release && valid() ? MotionEvent.ACTION_UP : MotionEvent.ACTION_CANCEL, x, y);
        }
        @Override public void run() { finish(true); }
        @Override public void onWindowFocusChanged(boolean focused) { if (!focused) finish(false); }
        @Override public void surfaceDestroyed(SurfaceHolder holder) { finish(false); }
        @Override public void surfaceCreated(SurfaceHolder holder) { finish(false); }
        @Override public void surfaceChanged(SurfaceHolder holder, int format, int w, int h) { finish(false); }
    }
    private static void send(Activity a,long down,int action,float x,float y){
        MotionEvent e=MotionEvent.obtain(down,SystemClock.uptimeMillis(),action,x,y,0);
        e.setSource(InputDevice.SOURCE_TOUCHSCREEN);
        try{a.dispatchTouchEvent(e);}finally{e.recycle();}
    }
    private void fail(RuntimeException ex) {
        release();
        retryAfter = SystemClock.uptimeMillis() + 15000;
        android.util.Log.w("ThorInput","Continuing on the upper display",ex);
    }

    private void release() {
        Board oldBoard = board;
        board = null;
        if (oldBoard != null) oldBoard.dispose();
        cancelPendingPress();
        Presentation old = panel;
        panel = null;
        if (old != null) {
            old.setOnDismissListener(null);
            try { old.dismiss(); } catch (RuntimeException ignored) {}
        }
    }

    private Display target() {
        DisplayManager dm = (DisplayManager)host.getSystemService(Context.DISPLAY_SERVICE);
        int primary = host.getWindowManager().getDefaultDisplay().getDisplayId();
        for (Display d : dm.getDisplays(DisplayManager.DISPLAY_CATEGORY_PRESENTATION)) {
            if (d.getDisplayId() == primary || !d.isValid() || d.getState()==Display.STATE_OFF) continue;
            Point size = new Point();
            d.getRealSize(size);
            if (Math.min(size.x,size.y)==1080 && Math.max(size.x,size.y)==1240) return d;
        }
        return null;
    }

    private static SurfaceView surface(View v) {
        if (v instanceof SurfaceView && v.isShown() && v.getWidth()>0 && v.getHeight()>0)
            return (SurfaceView)v;
        if (v instanceof ViewGroup) {
            ViewGroup parent=(ViewGroup)v;
            for (int i=0;i<parent.getChildCount();i++) {
                SurfaceView s=surface(parent.getChildAt(i));
                if (s!=null) return s;
            }
        }
        return null;
    }

    private void refresh() {
        if (SystemClock.uptimeMillis()<retryAfter) return;
        Display d=target();
        if (d==null) { release(); return; }
        if (panel==null || !panel.isShowing() || panel.getDisplay().getDisplayId()!=d.getDisplayId()) {
            release();
            panel=new Presentation(host,d,android.R.style.Theme_Material_NoActionBar_Fullscreen);
            panel.setOnDismissListener(dialog -> {if (dialog==panel) release();});
            panel.getWindow().addFlags(WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE);
            board=new Board(panel.getContext());
            panel.setContentView(board);
            panel.show();
            panel.getWindow().getDecorView().setSystemUiVisibility(5894);
            android.util.Log.i("ThorInput","Connected display "+d.getDisplayId());
        }

    }

    // Transport only. Unity sends the game's own second render pass.
    private static final class Board extends SurfaceView implements SurfaceHolder.Callback {
        private final Paint filter = new Paint(Paint.FILTER_BITMAP_FLAG);
        private final Rect destination = new Rect();
        private final HandlerThread output = new HandlerThread("ThorDisplay");
        private final Handler worker;
        private final Runnable drawNext = this::drawNext;
        // Only the producer and worker use this monitor. Neither holds it during
        // SurfaceHolder operations, and the UI thread never joins the worker.
        private final Bitmap[] frames = new Bitmap[2];
        private int posting = -1, pending = -1;
        private Session queued;
        private boolean scheduled;
        private int pointer = -1;
        private long downTime;

        Board(Context context) {
            super(context);
            output.start();
            worker = new Handler(output.getLooper());
            getHolder().addCallback(this);
        }

        private boolean owns(SurfaceHolder holder) {
            HandPanel owner = live;
            return owner != null && owner.board == this && holder == getHolder();
        }

        private void activate(SurfaceHolder holder, int w, int h) {
            if (!owns(holder)) return;
            Surface surface = holder.getSurface();
            if (w <= 0 || h <= 0 || !surface.isValid()) { invalidateSession(); return; }
            pointer = -1;
            current = new Session(this, current.generation + 1);
            live.cancelPendingPress();
        }

        private void invalidateSession() {
            pointer = -1;
            if (current.board == this) {
                current = new Session(null, current.generation + 1);
                HandPanel owner = live;
                if (owner != null && owner.board == this) owner.cancelPendingPress();
            }
        }

        @Override public void surfaceCreated(SurfaceHolder holder) {
            // Android follows creation with surfaceChanged, including on a
            // same-size replacement. Publish only after its final dimensions.
            if (owns(holder)) invalidateSession();
        }
        @Override public void surfaceChanged(SurfaceHolder holder, int format, int w, int h) {
            activate(holder, w, h);
        }
        @Override public void surfaceDestroyed(SurfaceHolder holder) {
            if (owns(holder)) invalidateSession();
        }
        void dispose() {
            invalidateSession();
            getHolder().removeCallback(this);
            output.quit();
        }

        void present(Session session, java.nio.ByteBuffer data, int width, int height) {
            synchronized (frames) {
                if (current != session) return;
                // One bitmap may be on the canvas. Replace any waiting frame in
                // place, copying Unity's borrowed JNI bytes before frame() returns.
                int slot = posting == 0 ? 1 : 0;
                Bitmap pixels = frames[slot];
                if (pixels == null || pixels.getWidth() != width || pixels.getHeight() != height) {
                    pixels = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888);
                    frames[slot] = pixels;
                }
                data.rewind();
                pixels.copyPixelsFromBuffer(data);
                if (current != session) return;
                pending = slot;
                queued = session;
                if (!scheduled) scheduled = worker.post(drawNext);
            }
        }

        private void drawNext() {
            Session session;
            synchronized (frames) {
                session = queued;
                posting = pending;
                pending = -1;
                queued = null;
            }
            boolean sent = postBitmap(session);
            synchronized (frames) {
                boolean retry = !sent && current == session && pending < 0;
                if (retry) {
                    pending = posting;
                    queued = session;
                }
                posting = -1;
                // A newer frame goes out immediately. Retry an unavailable
                // surface even if Unity never resends the final static frame.
                scheduled = pending >= 0 && current == queued && worker.postDelayed(drawNext, retry ? 8 : 0);
            }
        }

        private boolean postBitmap(Session session) {
            if (current != session) return false;
            SurfaceHolder holder = getHolder();
            try {
                Canvas canvas = holder.lockHardwareCanvas();
                if (canvas == null) return false;
                try {
                    Bitmap bitmap;
                    synchronized (frames) {
                        if (current != session) return false;
                        // BufferQueue may have stalled lockHardwareCanvas. Pick
                        // the newest image again before issuing the draw.
                        if (pending >= 0 && queued == session) {
                            posting = pending;
                            pending = -1;
                            queued = null;
                        }
                        bitmap = frames[posting];
                    }
                    canvas.scale(1f, -1f);
                    destination.set(0, -canvas.getHeight(), canvas.getWidth(), 0);
                    canvas.drawBitmap(bitmap, null, destination, filter);
                } finally {
                    holder.unlockCanvasAndPost(canvas);
                }
                return true;
            } catch (IllegalStateException | IllegalArgumentException | Surface.OutOfResourcesException unavailable) {
                return false;
            }
        }

        // Called under the queue monitor. Only the trailing move belongs to
        // this gesture. Never coalesce across a down, up or cancel boundary.
        private void discardUnreadMove(Session session) {
            Integer last = session.events.peekLast();
            if (last != null && (last >>> 24) == MotionEvent.ACTION_MOVE + 1)
                session.events.removeLast();
        }
        private void cancelPress(Session session) {
            if (pointer < 0) return;
            pointer = -1;
            synchronized (session.events) {
                discardUnreadMove(session);
                Integer last = session.events.peekLast();
                // Suppress an unread down altogether, otherwise tell Unity to cancel it.
                if (last != null && (last >>> 24) == MotionEvent.ACTION_DOWN + 1)
                    session.events.removeLast();
                else session.events.addLast((MotionEvent.ACTION_CANCEL + 1) << 24);
            }
        }
        @Override protected void onWindowVisibilityChanged(int visibility) {
            super.onWindowVisibilityChanged(visibility);
            Session session = current;
            if (visibility != VISIBLE && session.board == this) {
                cancelPress(session);
                HandPanel owner = live;
                if (owner != null && owner.board == this) owner.cancelPendingPress();
            }
        }
        @Override public boolean onTouchEvent(MotionEvent e) {
            Session session = current;
            if (session.board != this) return true;
            int action = e.getActionMasked();
            if (action == MotionEvent.ACTION_CANCEL || action == MotionEvent.ACTION_POINTER_DOWN ||
                action == MotionEvent.ACTION_POINTER_UP || e.getPointerCount() != 1 ||
                getWidth() <= 0 || getHeight() <= 0) {
                cancelPress(session);
                return true;
            }
            if (action == MotionEvent.ACTION_DOWN) {
                cancelPress(session);
                pointer = e.getPointerId(0);
                downTime = e.getDownTime();
            } else {
                if (pointer != e.getPointerId(0) || downTime != e.getDownTime()) {
                    cancelPress(session);
                    return true;
                }
                if (action == MotionEvent.ACTION_UP) pointer = -1;
                else if (action != MotionEvent.ACTION_MOVE) return true;
            }
            int x = Math.max(0, Math.min(1239, (int)(e.getX() * 1240 / getWidth())));
            int y = Math.max(0, Math.min(1079, (int)(e.getY() * 1080 / getHeight())));
            synchronized (session.events) {
                if (action == MotionEvent.ACTION_MOVE) discardUnreadMove(session);
                session.events.addLast(((action + 1) << 24) | (x << 12) | y);
            }
            return true;
        }
    }
}
