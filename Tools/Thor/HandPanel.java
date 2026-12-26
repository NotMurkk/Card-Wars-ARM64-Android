package io.notmurkk.dual;

import android.app.Activity;
import android.app.Presentation;
import android.content.Context;
import android.graphics.*;
import android.hardware.display.DisplayManager;
import android.os.*;
import android.view.*;
import java.util.Arrays;

// All events are delivered inside this Activity. No system input or capture permissions.
public final class HandPanel {
    private static HandPanel live;
    private final Activity host;
    private final Handler main = new Handler(Looper.getMainLooper());
    private Presentation panel;
    private Board board;
    private SurfaceView source;
    private long retryAfter;
    private boolean copying;
    private String last;

    private HandPanel(Activity a) { host = a; }

    public static void close(final Activity a) {
        a.runOnUiThread(() -> {
            if (live != null && live.host == a) { live.release(); live = null; }
        });
    }

    public static void render(final Activity a, final String hand) {
        a.runOnUiThread(() -> {
            if (a.isFinishing() || a.isDestroyed()) { close(a); return; }
            if (live == null || live.host != a) {
                if (live != null) live.release();
                live = new HandPanel(a);
            }
            try { live.refresh(hand); }
            catch (RuntimeException ex) { live.fail(ex); }
        });
    }

    public static void pad(final Activity a, final float dx, final float dy, final int buttons) {
        a.runOnUiThread(() -> {
            if (live != null && live.host == a && live.board != null && live.source != null)
                live.board.adjust(dx,dy,buttons);
        });
    }

    private void fail(RuntimeException ex) {
        release();
        retryAfter = SystemClock.uptimeMillis() + 15000;
        android.util.Log.w("ThorInput","Continuing on the upper display",ex);
    }

    private void release() {
        main.removeCallbacks(frame);
        if (board != null) board.stopTouch();
        board = null; source = null; last = null;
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

    private void refresh(String hand) {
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
            main.post(frame);
            android.util.Log.i("ThorInput","Connected display "+d.getDisplayId());
        }
        if (!hand.equals(last)) { last=hand; board.setHand(hand); }
    }

    // Only the game's own visible surface is sampled. Frames stay in RAM.
    private final Runnable frame = new Runnable() {
        public void run() {
            if (board==null || panel==null || !panel.isShowing()) return;
            try {
                if (source==null || !source.isShown() || !source.getHolder().getSurface().isValid())
                    source=surface(host.getWindow().getDecorView());
                final Board target=board;
                if (source!=null && !copying && target.getWidth()>0 && source.getWidth()>0 &&
                        source.getHolder().getSurface().isValid()) {
                    int w=Math.min(960,target.getWidth());
                    int h=Math.max(1,w*source.getHeight()/source.getWidth());
                    Bitmap next=target.back;
                    if (next==null || next.getWidth()!=w || next.getHeight()!=h)
                        next=Bitmap.createBitmap(w,h,Bitmap.Config.ARGB_8888);
                    final Bitmap buffer=next;
                    copying=true;
                    PixelCopy.request(source,buffer,status -> {
                        copying=false;
                        if (board==target && status==PixelCopy.SUCCESS) {
                            target.back=target.front;
                            target.front=buffer;
                            target.invalidate();
                        }
                    },main);
                }
                main.postDelayed(this,40);
            } catch (IllegalArgumentException e) {
                copying=false; source=null; main.postDelayed(this,300);
            } catch (RuntimeException e) { copying=false; fail(e); }
        }
    };

    private final class Board extends View {
        final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG|Paint.FILTER_BITMAP_FLAG);
        final RectF image=new RectF();
        final int[] origin=new int[2];
        Bitmap front,back;
        String[][] cards=new String[0][];
        String magic="";
        int focus=-1;
        int tracking=-1,slot=-1;
        long down;
        float px,py;
        boolean touching;
        float cardY,cardBottom;
        float cursorX=.5f,cursorY=.5f;
        long cursorUntil;
        boolean padDown;

        void adjust(float dx,float dy,int buttons) {
            if (tracking>=0 || image.isEmpty()) return;
            if ((buttons&4)!=0) { stopTouch(); cursorUntil=0; invalidate(); return; }
            if ((buttons&24)!=0 && cards.length>0 && !padDown) {
                focus=focus<0 ? 0 : (focus+((buttons&8)!=0?-1:1)+cards.length)%cards.length;
                if (cards[focus].length==6) {
                    cursorX=Float.parseFloat(cards[focus][4]);
                    cursorY=Float.parseFloat(cards[focus][5]);
                }
            }
            cursorX=Math.max(.002f,Math.min(.998f,cursorX+dx));
            cursorY=Math.max(.002f,Math.min(.998f,cursorY+dy));
            cursorUntil=SystemClock.uptimeMillis()+4000;
            if ((buttons&1)!=0 && !padDown) {
                padDown=true;
                touch(MotionEvent.ACTION_DOWN,cursorX,cursorY);
            } else if (padDown) touch(MotionEvent.ACTION_MOVE,cursorX,cursorY);
            if ((buttons&2)!=0 && padDown) {
                touch(MotionEvent.ACTION_UP,cursorX,cursorY);padDown=false;
            }
            invalidate();
        }

        Board(Context context) { super(context); setBackgroundColor(0xff0e141f); setClickable(true); }

        void setHand(String s) {
            String[] pieces=s.split("\\x1e",-1);
            magic=pieces[0];
            String[][] changed=new String[pieces.length-1][];
            for (int i=0;i<changed.length;i++) changed[i]=pieces[i+1].split("\\x1f",-1);
            if (focus>=changed.length || (focus>=0 && !Arrays.equals(cards[focus],changed[focus]))) focus=-1;
            cards=changed;
            invalidate();
        }
        void label(Canvas c,String value,float x,float y,float size,float maxWidth,int color) {
            paint.setTextSize(size); paint.setColor(color); paint.setTypeface(Typeface.DEFAULT_BOLD);
            if (paint.measureText(value)>maxWidth) {
                int n=paint.breakText(value,true,Math.max(0,maxWidth-paint.measureText("…")),null);
                value=value.substring(0,n)+"…";
            }
            c.drawText(value,x,y,paint);
        }
        protected void onDraw(Canvas c) {
            float w=getWidth(),h=getHeight();
            if (front==null) { label(c,"Connecting to the upper screen…",w*.08f,h*.5f,w*.033f,w*.84f,0xffe9d49f); return; }
            float ratio=(float)front.getWidth()/front.getHeight();
            float ih=Math.min(w/ratio,h*.70f), iw=ih*ratio;
            image.set((w-iw)/2,0,(w+iw)/2,ih);
            c.drawBitmap(front,null,image,paint);
            if (padDown || SystemClock.uptimeMillis()<cursorUntil) {
                float x=image.left+cursorX*image.width(), cy=image.top+cursorY*image.height();
                paint.setStyle(Paint.Style.STROKE);
                paint.setColor(0xc0000000);paint.setStrokeWidth(10f);c.drawCircle(x,cy,20f,paint);
                paint.setColor(padDown?0xffffbc44:0xffffffff);paint.setStrokeWidth(5f);c.drawCircle(x,cy,20f,paint);
                paint.setStyle(Paint.Style.FILL);
            }
            float y=image.bottom,u=(h-y)/340f;
            cardY=y+16*u;cardBottom=y+166*u;
            int count=cards.length;
            if (count==0) {
                label(c,magic.isEmpty()?"Touch the board above to play":"Magic   "+magic,w*.04f,y+120*u,36*u,w*.92f,0xffffdb87);
                label(c,"Tap, hold or drag here just as on the upper screen.",w*.04f,y+185*u,29*u,w*.92f,0xffb4cbdc);
                return;
            }
            float step=w/count;
            for (int i=0;i<count;i++) {
                String[] card=cards[i]; if(card.length!=6) continue;
                float x=i*step+6*u, wid=step-12*u;
                paint.setColor(focus==i?0xff226969:0xff21364a);
                c.drawRoundRect(x,cardY,x+wid,cardBottom,15*u,15*u,paint);
                label(c,card[1]+"  •  "+card[2].split("  ")[0],x+12*u,cardY+49*u,27*u,wid-20*u,0xffffd481);
                label(c,card[0],x+12*u,cardY+111*u,32*u,wid-22*u,0xfff7f4ea);
            }
            String[] selected=focus>=0?cards[focus]:null;
            String name="Magic "+magic+"     "+(selected==null?"Tap to inspect a card, or drag it onto the board.":selected[0]+"     "+selected[2]);
            label(c,name,w*.025f,y+216*u,30*u,w*.95f,0xffffdc97);
            String info=selected==null?"The upper screen remains playable.":selected[3].replace('\n',' ');
            for(int i=0;i<2 && !info.isEmpty();i++) {
                paint.setTextSize(28*u);
                int n=paint.breakText(info,true,w*.94f,null);
                if (i==0 && n<info.length()) {int cut=info.lastIndexOf(' ',n);if(cut>0)n=cut;}
                label(c,i==1?info:info.substring(0,n),w*.025f,y+(268+40*i)*u,28*u,w*.95f,0xfff1f3ee);
                info=info.substring(n).trim();
            }
        }
        void touch(int action,float x,float y) {
            if(source==null || !source.isShown()) return;
            if(action==MotionEvent.ACTION_DOWN){down=SystemClock.uptimeMillis(); touching=true;}
            else if(!touching) return;
            px=Math.min(.9999f,Math.max(0,x));py=Math.min(.9999f,Math.max(0,y));
            source.getLocationInWindow(origin);
            MotionEvent event=MotionEvent.obtain(down,SystemClock.uptimeMillis(),action,
                  origin[0]+px*source.getWidth(),origin[1]+py*source.getHeight(),0);
            event.setSource(InputDevice.SOURCE_TOUCHSCREEN);
            try{host.dispatchTouchEvent(event);}finally{event.recycle();}
            if(action==MotionEvent.ACTION_UP||action==MotionEvent.ACTION_CANCEL)touching=false;
        }
        void stopTouch() {
            if (touching) touch(MotionEvent.ACTION_CANCEL,px,py);
            touching=false;tracking=-1;slot=-1;padDown=false;
        }
        public boolean onTouchEvent(MotionEvent e) {
            int a=e.getActionMasked();
            if (a==MotionEvent.ACTION_CANCEL || image.isEmpty()) {stopTouch();return true;}
            if(a==MotionEvent.ACTION_DOWN) {
                stopTouch();
                tracking=e.getPointerId(0);
                if(e.getY()>=cardY && e.getY()<cardBottom && cards.length>0) {
                    focus=slot=Math.min(cards.length-1,(int)(e.getX()*cards.length/getWidth()));
                    invalidate();return true;
                }
                if(!image.contains(e.getX(),e.getY())){tracking=-1;return true;}
            }
            int pointer=e.findPointerIndex(tracking);
            if(pointer<0)return true;
            float x=(e.getX(pointer)-image.left)/image.width(),y=(e.getY(pointer)-image.top)/image.height();
            if(a==MotionEvent.ACTION_POINTER_UP && e.getPointerId(e.getActionIndex())==tracking)a=MotionEvent.ACTION_UP;
            if(a==MotionEvent.ACTION_DOWN) touch(a,x,y);
            if(a==MotionEvent.ACTION_MOVE) {
                if(slot>=0 && !touching && y<1 && slot<cards.length && cards[slot].length==6) {
                    touch(MotionEvent.ACTION_DOWN,Float.parseFloat(cards[slot][4]),Float.parseFloat(cards[slot][5]));
                    slot=-1;
                }
                if(touching)touch(a,x,y);
            }
            if(a==MotionEvent.ACTION_UP) {
                if(touching)touch(a,x,y);
                stopTouch();
            }
            return true;
        }
    }
}
