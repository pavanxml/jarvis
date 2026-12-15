package com.pavanxml.jarvisvoice;

import android.app.KeyguardManager;
import android.content.Context;
import android.content.pm.PackageManager;
import android.media.AudioManager;
import android.os.PowerManager;

final class CallControl {
    static boolean unlocked(Context c){
        return c.getSystemService(PowerManager.class).isInteractive()&&!c.getSystemService(KeyguardManager.class).isKeyguardLocked();
    }
    // Pause for calls without requesting phone state or contact access.
    static boolean talking(Context c){
        int mode=c.getSystemService(AudioManager.class).getMode();
        return mode==AudioManager.MODE_IN_CALL||mode==AudioManager.MODE_IN_COMMUNICATION;
    }
}
