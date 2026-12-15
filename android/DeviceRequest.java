package com.pavanxml.jarvisvoice;

import java.util.Locale;
import java.util.regex.*;

final class DeviceRequest {
    final String kind,label;
    final int value;
    DeviceRequest(String kind,int value,String label){this.kind=kind;this.value=value;this.label=label;}
    DeviceRequest(String kind){this(kind,0,"");}
    static int amount(String text){
        String[] numbers={"zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen","sixteen","seventeen","eighteen","nineteen","twenty"};
        if(text.matches("\\d{1,5}"))return Integer.parseInt(text);
        for(int i=0;i<numbers.length;i++)if(text.equals(numbers[i]))return i;
        if(text.equals("a")||text.equals("an"))return 1;
        if(text.equals("thirty"))return 30;
        if(text.equals("forty"))return 40;
        if(text.equals("fifty"))return 50;
        if(text.equals("sixty"))return 60;
        if(text.equals("seventy"))return 70;
        if(text.equals("eighty"))return 80;
        if(text.equals("ninety"))return 90;
        return -1;
    }
    static boolean reelApp(String id){
        return "com.instagram.android".equals(id)||"com.instagram.lite".equals(id)||
            "com.google.android.youtube".equals(id)||"com.facebook.katana".equals(id)||
            "com.zhiliaoapp.musically".equals(id);
    }
    static String media(String words){
        String s=words.replaceFirst("^(?:can you |could you )?(?:please )?","").replaceFirst(" please$","");
        String reel="(?:reels?|reals?|shorts?|videos?)";
        String track="(?:tracks?|songs?|music|episodes?|podcasts?)";
        String article="(?:(?:this|that|the|my|a) )?";
        if(s.matches("swipe up|scroll down|(?:go to |move to |play |show me )?(?:the )?(?:next|another) "+reel+
                "|(?:move|change|skip|swipe|scroll) "+article+reel+"(?: up)?"))return "reelNext";
        if(s.matches("swipe down|scroll up|(?:go (?:back )?to |move to |play |show me )?(?:the )?(?:previous|last) "+reel+
                "|(?:go back|back) (?:one )?"+reel))return "reelPrevious";
        if(s.matches("pause|(?:pause|stop) "+article+"(?:playback|video|radio|"+track+")"))return "pause";
        if(s.matches("play|resume|(?:resume|play|continue) "+article+"(?:playback|video|radio|"+track+")"))return "play";
        if(s.matches("skip|next|skip it|(?:skip|change|switch) "+article+track+
                "|(?:play |skip to |go to |move to )?(?:the )?(?:next|another|skip) "+track))return "next";
        if(s.matches("previous|(?:play |go back to |go to )?(?:the )?(?:previous|last) "+track))return "previous";
        return null;
    }
    static DeviceRequest parse(String text){
        if(text==null||text.length()>350)return null;
        String s=text.trim().toLowerCase(Locale.ROOT).replace("’","'").replaceAll("\\s+"," ")
            .replaceFirst("^(?:hey[, ]+jarvis[,!. ]+)?(?:please )?","").replaceFirst("[.?!]+$","").replaceFirst(" please$","");
        if(s.matches("good morning|morning briefing|start my day"))return new DeviceRequest("briefing");
        Matcher memory=Pattern.compile("(?:take a note|make a note|remember that|note down)[, :]+(.{1,260})").matcher(s);
        if(memory.matches())return new DeviceRequest("note",0,memory.group(1));
        if(s.matches("(?:read|show)(?: me)? (?:my |the )?(?:last |latest )?note"))return new DeviceRequest("readNote");
        if(s.matches("(?:open|show) (?:my )?(?:calendar|schedule)"))return new DeviceRequest("calendar");
        if(s.matches("(?:open|show) (?:the )?(?:dialer|phone app|phone)"))return new DeviceRequest("dialer");
        if(s.matches("(?:open|show) (?:my )?contacts"))return new DeviceRequest("contacts");
        if(s.matches("(?:open|show) (?:my )?(?:phone|device|system) settings"))return new DeviceRequest("settings");
        if(s.matches("(?:open|show) (?:my )?(?:sound|volume) settings"))return new DeviceRequest("sound");
        if(s.matches("(?:open|show) (?:my )?(?:display|brightness) settings"))return new DeviceRequest("display");
        if(s.matches("(?:what(?:'s| is) (?:my |the )?|check (?:my )?)?battery(?: level| status| percentage)?|how much battery(?: is)? left"))return new DeviceRequest("battery");
        if(s.matches("(?:turn (?:the )?)?(?:media )?volume up|increase (?:the )?volume|turn it up"))return new DeviceRequest("louder");
        if(s.matches("(?:turn (?:the )?)?(?:media )?volume down|decrease (?:the )?volume|turn it down"))return new DeviceRequest("quieter");
        Matcher m=Pattern.compile("(?:set (?:the )?)?(?:media )?volume (?:to )?(\\w+)(?:%| percent)?").matcher(s);
        if(m.matches()){
            int n=amount(m.group(1));if(n>=0&&n<=100)return new DeviceRequest("volume",n,"");
        }
        String control=media(s);
        if(control!=null)return new DeviceRequest(control);
        if(s.matches("(?:open|show) (?:my )?(?:clock|alarms)"))return new DeviceRequest("clock");
        if(s.matches("(?:open|show) wi[ -]?fi settings"))return new DeviceRequest("wifi");
        if(s.matches("(?:open|show) bluetooth settings"))return new DeviceRequest("bluetooth");
        if(s.matches("(?:show|read|read out|what is on|what's on) (?:my |the )?shopping list|shopping list"))return new DeviceRequest("list");
        m=Pattern.compile("(add|remove) (.{1,80}?) (to|from) (?:my |the )?shopping list").matcher(s);
        if(m.matches()&&m.group(1).equals("add")==m.group(3).equals("to"))return new DeviceRequest(m.group(1),0,m.group(2));
        m=Pattern.compile("(?:set |start )?(?:(?:an? |the )?timer (?:for )?|(?:an? )?)?(\\w+) (second|minute|hour)s?(?: timer)?").matcher(s);
        if(m.matches()&&s.contains("timer"))return duration(m.group(1),m.group(2),"Timer");
        m=Pattern.compile("remind me to (.{1,100}?) in (\\w+) (second|minute|hour)s?").matcher(s);
        if(m.matches())return duration(m.group(2),m.group(3),m.group(1));
        m=Pattern.compile("(?:(?:set |create )?(?:an? )?alarm (?:for |at )?|wake me (?:up )?at |remind me to (.{1,100}?) at )(\\w+)(?:[: ](\\d\\d|fifteen|thirty|forty five))? ?([ap])?\\.? ?m?\\.?").matcher(s);
        if(m.matches()){
            int h=amount(m.group(2)),minute=m.group(3)==null?0:m.group(3).equals("forty five")?45:amount(m.group(3));
            if(h<0||h>23||minute<0||minute>59)return new DeviceRequest("badTime");
            if(m.group(4)!=null){
                if(h<1||h>12)return new DeviceRequest("badTime");
                h=h%12+(m.group(4).equals("p")?12:0);
            }else if(h>0&&h<=12&&m.group(3)==null)return new DeviceRequest("badTime");
            return new DeviceRequest("alarm",h*60+minute,m.group(1)==null?"Alarm":m.group(1));
        }
        DeviceRequest skill=AssistantSkills.parse(s);
        if(skill!=null)return skill;
        if(s.matches("(?:what(?:'s| is) (?:the )?|show (?:me )?(?:the )?)?(?:weather|forecast)(?: (?:in|for) .{1,64}| today| tomorrow)?|(?:show (?:me )?)?(?:the )?(?:latest |today's )?news"))
            return new DeviceRequest("search",0,s);
        return null;
    }
    private static DeviceRequest duration(String n,String unit,String title){
        int seconds=amount(n)*(unit.equals("hour")?3600:unit.equals("minute")?60:1);
        return seconds>0&&seconds<=86400?new DeviceRequest("timer",seconds,title):new DeviceRequest("badTime");
    }
}
