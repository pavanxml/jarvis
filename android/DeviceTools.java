package com.pavanxml.jarvisvoice;

import android.content.*;
import android.media.AudioManager;
import android.net.Uri;
import android.os.BatteryManager;
import android.provider.AlarmClock;
import android.provider.Settings;
import android.view.KeyEvent;
import java.util.*;

final class DeviceTools {
    static Intent external(Context c,DeviceRequest r){
        switch(r.kind){
            case "orders":return new Intent(Intent.ACTION_VIEW,Uri.parse("https://www.amazon.in/gp/your-account/order-history"));
            case "homeDashboard":
                Intent home=c.getPackageManager().getLaunchIntentForPackage("io.homeassistant.companion.android");
                if(home==null)throw new ActivityNotFoundException("Home Assistant");
                return home;
            case "music":
                Intent play=new Intent(android.provider.MediaStore.INTENT_ACTION_MEDIA_PLAY_FROM_SEARCH)
                    .putExtra(android.app.SearchManager.QUERY,r.label);
                if(play.resolveActivity(c.getPackageManager())!=null)return play;
                return new Intent(Intent.ACTION_VIEW,Uri.parse("https://music.youtube.com/search?q="+Uri.encode(r.label)));
            case "traffic":
                return new Intent(Intent.ACTION_VIEW,Uri.parse(r.label.isEmpty()?"https://www.google.com/maps/@?api=1&map_action=map&layer=traffic":
                    "https://www.google.com/maps/dir/?api=1&travelmode=driving&destination="+Uri.encode(r.label)));
            case "event":
                Intent edit=new Intent(Intent.ACTION_INSERT,android.provider.CalendarContract.Events.CONTENT_URI)
                    .putExtra(android.provider.CalendarContract.Events.TITLE,r.label);
                if(r.value>=0){
                    Calendar begin=Calendar.getInstance();
                    begin.add(Calendar.DAY_OF_YEAR,r.value/1440);
                    begin.set(Calendar.HOUR_OF_DAY,r.value/60%24);begin.set(Calendar.MINUTE,r.value%60);
                    begin.set(Calendar.SECOND,0);begin.set(Calendar.MILLISECOND,0);
                    edit.putExtra(android.provider.CalendarContract.EXTRA_EVENT_BEGIN_TIME,begin.getTimeInMillis());
                    edit.putExtra(android.provider.CalendarContract.EXTRA_EVENT_END_TIME,begin.getTimeInMillis()+3600000L);
                }
                return edit;
            case "calendar":return new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_APP_CALENDAR);
            case "contacts":return new Intent(Intent.ACTION_VIEW,android.provider.ContactsContract.Contacts.CONTENT_URI);
            case "dialer":return new Intent(Intent.ACTION_DIAL);
            case "settings":return new Intent(Settings.ACTION_SETTINGS);
            case "sound":return new Intent(Settings.ACTION_SOUND_SETTINGS);
            case "display":return new Intent(Settings.ACTION_DISPLAY_SETTINGS);
            case "alarm":
                return new Intent(AlarmClock.ACTION_SET_ALARM).putExtra(AlarmClock.EXTRA_HOUR,r.value/60)
                    .putExtra(AlarmClock.EXTRA_MINUTES,r.value%60).putExtra(AlarmClock.EXTRA_MESSAGE,r.label)
                    .putExtra(AlarmClock.EXTRA_SKIP_UI,false);
            case "timer":
                return new Intent(AlarmClock.ACTION_SET_TIMER).putExtra(AlarmClock.EXTRA_LENGTH,r.value)
                    .putExtra(AlarmClock.EXTRA_MESSAGE,r.label).putExtra(AlarmClock.EXTRA_SKIP_UI,true);
            case "clock":return new Intent(AlarmClock.ACTION_SHOW_ALARMS);
            case "wifi":return new Intent(Settings.ACTION_WIFI_SETTINGS);
            case "bluetooth":return new Intent(Settings.ACTION_BLUETOOTH_SETTINGS);
            case "search":return new Intent(Intent.ACTION_VIEW,Uri.parse("https://www.google.com/search").buildUpon().appendQueryParameter("q",r.label).build());
            default:return null;
        }
    }
    static String apply(Context context,DeviceRequest r){
        AudioManager audio=context.getSystemService(AudioManager.class);
        int music=AudioManager.STREAM_MUSIC;
        switch(r.kind){
            case "reelNext":case "reelPrevious":
                return "Enable reel controls and background listening in Settings, then switch to your short video.";
            case "bedtime":
                apply(context,new DeviceRequest("pause"));
                return "Good night. I requested a pause. "+apply(context,new DeviceRequest("battery"));
            case "focus":
                apply(context,new DeviceRequest("pause"));
                return "I requested a pause. Your study session starts now. "+apply(context,new DeviceRequest("readNote"));
            case "briefing":
                String now=java.text.DateFormat.getDateTimeInstance(java.text.DateFormat.FULL,java.text.DateFormat.SHORT).format(new Date());
                int count=context.getSharedPreferences("lists",Context.MODE_PRIVATE).getStringSet("shopping",Collections.emptySet()).size();
                return now+". "+apply(context,new DeviceRequest("battery"))+" You have "+count+(count==1?" item":" items")+" on your shopping list.";
            case "note":case "readNote":
                SharedPreferences memo=context.getSharedPreferences("notes",Context.MODE_PRIVATE);
                if(r.kind.equals("note")){memo.edit().putString("latest",r.label).apply();return "Note saved.";}
                return memo.getString("latest","No saved note.");
            case "badTime":return "Try seven A M, or a timer in minutes.";
            case "battery":
                BatteryManager b=context.getSystemService(BatteryManager.class);
                int battery=b.getIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY);
                return battery>=0&&battery<=100?"Battery at "+battery+"%"+(b.isCharging()?", charging.":"."):"Battery unavailable.";
            case "louder":case "quieter":case "volume":
                if(audio.isVolumeFixed())return "Use your device’s volume controls.";
                int max=audio.getStreamMaxVolume(music);
                if(r.kind.equals("volume"))audio.setStreamVolume(music,Math.round(max*r.value/100f),AudioManager.FLAG_SHOW_UI);
                else audio.adjustStreamVolume(music,r.kind.equals("louder")?AudioManager.ADJUST_RAISE:AudioManager.ADJUST_LOWER,AudioManager.FLAG_SHOW_UI);
                return "Media volume "+Math.round(100f*audio.getStreamVolume(music)/Math.max(1,max))+"%.";
            case "play":case "pause":case "next":case "previous":
                int code=r.kind.equals("play")?KeyEvent.KEYCODE_MEDIA_PLAY:r.kind.equals("pause")?KeyEvent.KEYCODE_MEDIA_PAUSE:
                    r.kind.equals("next")?KeyEvent.KEYCODE_MEDIA_NEXT:KeyEvent.KEYCODE_MEDIA_PREVIOUS;
                long pressed=android.os.SystemClock.uptimeMillis();
                audio.dispatchMediaKeyEvent(new KeyEvent(pressed,pressed,KeyEvent.ACTION_DOWN,code,0));
                audio.dispatchMediaKeyEvent(new KeyEvent(pressed,android.os.SystemClock.uptimeMillis(),KeyEvent.ACTION_UP,code,0));
                return r.kind.equals("play")?"Play requested.":r.kind.equals("pause")?"Pause requested.":
                    r.kind.equals("next")?"Next track requested.":"Previous track requested.";
            case "list":case "add":case "remove":
                SharedPreferences prefs=context.getSharedPreferences("lists",Context.MODE_PRIVATE);
                Set<String> items=new TreeSet<>(prefs.getStringSet("shopping",Collections.emptySet()));
                if(r.kind.equals("list"))return items.isEmpty()?"Your shopping list is empty.":String.join(", ",items);
                boolean add=r.kind.equals("add");
                if(add&&items.size()>=40)return "Your shopping list is full.";
                if(!(add?items.add(r.label):items.remove(r.label)))return add?"Already listed.":"That item isn’t on your list.";
                prefs.edit().putStringSet("shopping",items).apply();
                return (add?"Added ":"Removed ")+r.label+".";
            default:return "Try that in JARVIS.";
        }
    }
}
