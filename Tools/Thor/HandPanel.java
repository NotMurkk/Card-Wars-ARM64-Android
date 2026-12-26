package io.notmurkk.dual;

import android.app.Activity;
import android.app.Presentation;
import android.content.Context;
import android.graphics.*;
import android.hardware.display.DisplayManager;
import android.os.*;
import android.view.*;


// All events are delivered inside this Activity. No system input or capture permissions.
public final class HandPanel {
    private static volatile HandPanel live;
    private final Activity host;
    private Presentation panel;
    private volatile Board board;
    private long retryAfter;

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

    private static volatile boolean ready;
    private static final java.util.concurrent.ConcurrentLinkedQueue<Integer> events=new java.util.concurrent.ConcurrentLinkedQueue<>();
    public static int poll(){
        if(!ready)return -1;
        Integer e=events.poll();
        return e==null?0:e;
    }
    public static void frame(java.nio.ByteBuffer data,int width,int height) {
        HandPanel controller=live;
        Board b=controller==null?null:controller.board;
        if(b!=null && ready)b.present(data,width,height);
    }
    public static void tap(Activity a, float x,float y){
        a.runOnUiThread(()->{
            if(live==null||live.host!=a||!ready)return;
            SurfaceView s=surface(a.getWindow().getDecorView());
            if(s==null)return;
            int[] origin=new int[2];s.getLocationInWindow(origin);
            final float u=origin[0]+x*s.getWidth(),v=origin[1]+y*s.getHeight();
            final long t=SystemClock.uptimeMillis();
            send(a,t,0,u,v);
            s.postDelayed(()->{if(live!=null && live.host==a)send(a,t,1,u,v);},68);
        });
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
        ready=false;events.clear();
        board = null;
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
        private Bitmap pixels;
        private final Paint filter=new Paint(Paint.FILTER_BITMAP_FLAG);
        Board(Context context){super(context);getHolder().addCallback(this);}
        public void surfaceCreated(SurfaceHolder h){ready=true;}
        public void surfaceChanged(SurfaceHolder h,int f,int w,int height){ready=true;}
        public void surfaceDestroyed(SurfaceHolder h){ready=false;events.clear();}
        void present(java.nio.ByteBuffer data,int width,int height){
            if(!getHolder().getSurface().isValid())return;
            if(pixels==null||pixels.getWidth()!=width||pixels.getHeight()!=height)
                pixels=Bitmap.createBitmap(width,height,Bitmap.Config.ARGB_8888);
            data.rewind();
            pixels.copyPixelsFromBuffer(data);
            Canvas c=null;
            try{
                c=getHolder().lockHardwareCanvas();
                if(c!=null){
                    c.scale((float)c.getWidth()/width,-(float)c.getHeight()/height);
                    c.drawBitmap(pixels,0,-height,filter);
                }
            }catch(IllegalStateException ignored){}finally{
                if(c!=null)try{getHolder().unlockCanvasAndPost(c);}catch(IllegalStateException ignored){}
            }
        }
        public boolean onTouchEvent(MotionEvent e){
            int a=e.getActionMasked();
            if(a!=0 && a!=1 && a!=3)return true;
            int x=Math.max(0,Math.min(1239,(int)(e.getX()*1240/getWidth())));
            int y=Math.max(0,Math.min(1079,(int)(e.getY()*1080/getHeight())));
            events.offer(((a+1)<<24)|(x<<12)|y);
            return true;
        }
    }
}
