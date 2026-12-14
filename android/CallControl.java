package com.pavanxml.jarvisvoice;

import android.Manifest;
import android.app.KeyguardManager;
import android.content.Context;
import android.content.pm.PackageManager;
import android.media.AudioManager;
import android.os.PowerManager;
import android.telecom.TelecomManager;
import android.telecom.VideoProfile;
import android.telephony.TelephonyManager;

final class CallControl {
    static boolean unlocked(Context c){
        return c.getSystemService(PowerManager.class).isInteractive()&&!c.getSystemService(KeyguardManager.class).isKeyguardLocked();
    }
    static boolean granted(Context c,String permission){
        return c.checkSelfPermission(permission)==PackageManager.PERMISSION_GRANTED;
    }
    static boolean enabled(Context c){
        return c.getSharedPreferences("voice",Context.MODE_PRIVATE).getBoolean("answer",false)
            && granted(c,Manifest.permission.ANSWER_PHONE_CALLS)&&granted(c,Manifest.permission.READ_PHONE_STATE);
    }
    // No phone numbers or call logs are read here. Use the system-wide state for dual SIM phones.
    @SuppressWarnings("deprecation")
    static int state(Context c){
        if(!granted(c,Manifest.permission.READ_PHONE_STATE))return -1;
        try{return c.getSystemService(TelephonyManager.class).getCallState();}
        catch(RuntimeException e){return -1;}
    }
    static boolean talking(Context c){
        int mode=c.getSystemService(AudioManager.class).getMode();
        return mode==AudioManager.MODE_IN_CALL||mode==AudioManager.MODE_IN_COMMUNICATION||
            state(c)==TelephonyManager.CALL_STATE_OFFHOOK;
    }
    @SuppressWarnings("deprecation")
    static String answer(Context c){
        if(!enabled(c))return "Enable Voice answering in Settings.";
        if(!unlocked(c))return "Unlock your phone to answer.";
        if(talking(c))return "A call is already active.";
        if(state(c)!=TelephonyManager.CALL_STATE_RINGING)return "No incoming mobile call.";
        try{
            TelecomManager manager=c.getSystemService(TelecomManager.class);
            if(manager!=null){
                manager.acceptRingingCall(VideoProfile.STATE_AUDIO_ONLY);
                return "";
            }
        }catch(RuntimeException ignored){}
        return "Use your phone’s Answer button.";
    }
}
