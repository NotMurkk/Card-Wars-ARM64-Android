package io.notmurkk.dual;

import android.app.Activity;
import android.app.Presentation;
import android.content.Context;
import android.graphics.Point;
import android.graphics.Typeface;
import android.hardware.display.DisplayManager;
import android.view.Display;
import android.view.Gravity;
import android.view.View;
import android.view.WindowManager;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.util.Arrays;

// No permission requests, network calls, persistent storage or secondary game instance.
public final class HandPanel {
    private static Presentation panel;
    private static Activity host;
    private static String previous;
    private static String selected;
    private static long retryAfter;

    private static void clear() {
        Presentation old = panel;
        panel = null;
        previous = null;
        selected = null;
        host = null;
        if (old != null) {
            old.setOnDismissListener(null);
            try { old.dismiss(); } catch (RuntimeException ignored) {}
        }
    }

    public static void close(final Activity activity) {
        activity.runOnUiThread(() -> { if (host == activity) clear(); });
    }

    private static Display find(Activity activity) {
        DisplayManager dm = (DisplayManager) activity.getSystemService(Context.DISPLAY_SERVICE);
        if (dm == null) return null;
        int primary = activity.getWindowManager().getDefaultDisplay().getDisplayId();
        for (Display d : dm.getDisplays(DisplayManager.DISPLAY_CATEGORY_PRESENTATION)) {
            if (d.getDisplayId() == primary || !d.isValid() || d.getState() == Display.STATE_OFF)
                continue;
            Point size = new Point();
            d.getRealSize(size);
            if (Math.min(size.x,size.y) == 1080 && Math.max(size.x,size.y) == 1240)
                return d;
        }
        return null;
    }

    public static void render(final Activity activity, final String text) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed()) {
                if (host == activity) clear();
                return;
            }
            if (android.os.SystemClock.elapsedRealtime() < retryAfter) return;
            try {
                Display d = find(activity);
                if (d == null) { clear(); return; }
                if (host != activity || panel == null || !panel.isShowing()
                        || panel.getDisplay().getDisplayId() != d.getDisplayId()) {
                    clear();
                    host = activity;
                    panel = new Presentation(activity,d,android.R.style.Theme_Material_NoActionBar_Fullscreen);
                    panel.setOnDismissListener(dialog -> {
                        if (panel == dialog) { panel = null; host = null; previous = selected = null; }
                    });
                    panel.getWindow().addFlags(WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE);
                    panel.show();
                    panel.getWindow().getDecorView().setSystemUiVisibility(5894);
                }
                if (!text.equals(previous)) {
                    draw(text);
                    previous = text;
                }
            } catch (RuntimeException e) {
                clear();
                retryAfter = android.os.SystemClock.elapsedRealtime() + 30000;
                android.util.Log.w("HandPanel","Second display unavailable",e);
            }
        });
    }

    private static TextView label(Context c, String s, int color, int sp, boolean bold) {
        TextView t = new TextView(c);
        t.setText(s);
        t.setTextColor(color);
        t.setTextSize(sp);
        t.setGravity(Gravity.CENTER_VERTICAL);
        if (bold) t.setTypeface(Typeface.DEFAULT_BOLD);
        return t;
    }

    private static void draw(String text) {
        Context c = panel.getContext();
        int u = Math.max(1, Math.round(c.getResources().getDisplayMetrics().density * 4));
        String[] hand = text.split("\\x1e",-1);
        if (selected == null || !Arrays.asList(hand).contains(selected))
            selected = hand.length > 1 ? hand[1] : null;
        LinearLayout root = new LinearLayout(c);
        root.setBackgroundColor(0xff101a25);
        root.setPadding(u*3,u*2,u*3,u*2);
        root.setOrientation(LinearLayout.VERTICAL);
        TextView head = label(c,"Hand   " + (hand.length-1) + "       Magic   " + hand[0],0xffffdc8c,17,true);
        head.setPadding(u,0,u,u);
        root.addView(head);
        ScrollView list = new ScrollView(c);
        LinearLayout rows = new LinearLayout(c);
        rows.setOrientation(LinearLayout.VERTICAL);
        list.addView(rows);
        root.addView(list,new LinearLayout.LayoutParams(-1,0,3f));
        TextView detail = label(c,"Waiting for the draw",0xffeeeadd,15,false);
        detail.setPadding(u,2*u,u,u);
        ScrollView scroll = new ScrollView(c);
        scroll.addView(detail);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,2f));
        for (int i=1; i<hand.length; i++) {
            final String key=hand[i];
            final String[] card=key.split("\\x1f",-1);
            if (card.length != 4) continue;
            TextView row=label(c,card[1]+"     "+card[0],0xfff6f3e9,16,true);
            row.setPadding(u*3,u,u*2,u);
            row.setMinHeight(11*u);
            rows.addView(row,new LinearLayout.LayoutParams(-1,-2));
            row.setBackgroundColor(0xff192c3d);
            row.setOnClickListener(v -> {
                selected=key;
                for (int j=0;j<rows.getChildCount();j++)
                    rows.getChildAt(j).setBackgroundColor(0xff192c3d);
                v.setBackgroundColor(0xff28615f);
                detail.setText(card[2]+"\n"+card[3]);
                scroll.scrollTo(0,0);
            });
            if (key.equals(selected)) row.performClick();
        }
        panel.setContentView(root);
    }
}
