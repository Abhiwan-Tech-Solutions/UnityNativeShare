package com.opennativeshare;

import android.app.Activity;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.ClipData;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.net.Uri;
import android.os.Build;
import android.util.Log;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.util.ArrayList;

public class OpenNativeShareHelper {
    private static final String TAG = "OpenNativeShare";
    private static final String CB_OBJECT = "NativeShareCallbackReceiver";
    private static final String CB_METHOD = "OnNativeResult";
    private static BroadcastReceiver receiver;

    /** @param filesJoined absolute file paths separated by '\n' (may be empty) */
    public static boolean share(final Activity activity, final String title, final String subject,
                                final String text, final String filesJoined) {
        if (activity == null) return false;
        try {
            final Context ctx = activity.getApplicationContext();
            ArrayList<Uri> uris = new ArrayList<Uri>();
            ArrayList<String> mimes = new ArrayList<String>();
            copyFiles(ctx, filesJoined, uris, mimes);

            Intent intent = new Intent(uris.size() > 1 ? Intent.ACTION_SEND_MULTIPLE : Intent.ACTION_SEND);
            if (subject != null && subject.length() > 0) intent.putExtra(Intent.EXTRA_SUBJECT, subject);
            if (text != null && text.length() > 0) intent.putExtra(Intent.EXTRA_TEXT, text);

            if (uris.isEmpty()) {
                intent.setType("text/plain");
            } else {
                intent.setType(commonMime(mimes));
                if (uris.size() == 1) intent.putExtra(Intent.EXTRA_STREAM, uris.get(0));
                else intent.putParcelableArrayListExtra(Intent.EXTRA_STREAM, uris);
                ClipData clip = ClipData.newRawUri("", uris.get(0));
                for (int i = 1; i < uris.size(); i++) clip.addItem(new ClipData.Item(uris.get(i)));
                intent.setClipData(clip);
                intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
            }

            final CharSequence chooserTitle = (title != null && title.length() > 0) ? title : null;
            final Intent chooser;
            if (Build.VERSION.SDK_INT >= 22) {
                registerReceiver(ctx);
                Intent cb = new Intent(action(ctx)).setPackage(ctx.getPackageName());
                int flags = PendingIntent.FLAG_UPDATE_CURRENT;
                if (Build.VERSION.SDK_INT >= 31) flags |= 0x02000000; // FLAG_MUTABLE (system fills in the chosen component)
                PendingIntent pi = PendingIntent.getBroadcast(ctx, 0, cb, flags);
                chooser = Intent.createChooser(intent, chooserTitle, pi.getIntentSender());
            } else {
                chooser = Intent.createChooser(intent, chooserTitle);
            }
            chooser.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);

            activity.runOnUiThread(new Runnable() {
                @Override public void run() {
                    try { activity.startActivity(chooser); }
                    catch (Exception e) {
                        Log.e(TAG, "startActivity failed", e);
                        UnityPlayer.UnitySendMessage(CB_OBJECT, CB_METHOD, "4|");
                    }
                }
            });
            return true;
        } catch (Exception e) {
            Log.e(TAG, "share failed", e);
            return false;
        }
    }

    private static void copyFiles(Context ctx, String filesJoined, ArrayList<Uri> uris, ArrayList<String> mimes) throws Exception {
        if (filesJoined == null || filesJoined.length() == 0) return;
        File root = new File(ctx.getCacheDir(), OpenNativeShareProvider.DIR);
        root.mkdirs();
        // Remove share folders older than 1 hour (other apps may still be reading recent ones).
        File[] old = root.listFiles();
        if (old != null) for (File d : old)
            if (System.currentTimeMillis() - d.lastModified() > 3600L * 1000L) deleteRecursive(d);

        String folder = Long.toString(System.currentTimeMillis());
        File dir = new File(root, folder);
        dir.mkdirs();

        int i = 0;
        for (String path : filesJoined.split("\n")) {
            if (path.length() == 0) continue;
            File src = new File(path);
            if (!src.isFile()) { Log.w(TAG, "Missing file: " + path); continue; }
            String name = src.getName();
            if (new File(dir, name).exists()) name = (i) + "_" + name;
            File dst = new File(dir, name);
            InputStream in = new FileInputStream(src);
            OutputStream out = new FileOutputStream(dst);
            try {
                byte[] buf = new byte[64 * 1024];
                int n;
                while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
            } finally { in.close(); out.close(); }
            uris.add(new Uri.Builder().scheme("content").authority(OpenNativeShareProvider.authority(ctx))
                    .appendPath(folder).appendPath(name).build());
            mimes.add(OpenNativeShareProvider.mimeFor(name));
            i++;
        }
    }

    private static String commonMime(ArrayList<String> mimes) {
        String first = mimes.get(0);
        boolean same = true, sameType = true;
        String type = first.substring(0, first.indexOf('/') < 0 ? first.length() : first.indexOf('/'));
        for (String m : mimes) {
            if (!m.equals(first)) same = false;
            if (!m.startsWith(type + "/")) sameType = false;
        }
        if (same) return first;
        if (sameType) return type + "/*";
        return "*/*";
    }

    private static void deleteRecursive(File f) {
        File[] kids = f.listFiles();
        if (kids != null) for (File k : kids) deleteRecursive(k);
        f.delete();
    }

    private static String action(Context ctx) { return ctx.getPackageName() + ".OPENNATIVESHARE_CHOSEN"; }

    private static synchronized void registerReceiver(Context ctx) {
        if (receiver != null) return;
        receiver = new BroadcastReceiver() {
            @Override public void onReceive(Context c, Intent i) {
                ComponentName cn = i.getParcelableExtra(Intent.EXTRA_CHOSEN_COMPONENT);
                UnityPlayer.UnitySendMessage(CB_OBJECT, CB_METHOD, "1|" + (cn != null ? cn.getPackageName() : ""));
            }
        };
        IntentFilter f = new IntentFilter(action(ctx));
        if (Build.VERSION.SDK_INT >= 33) ctx.registerReceiver(receiver, f, 4 /* RECEIVER_NOT_EXPORTED */);
        else ctx.registerReceiver(receiver, f);
    }
}
