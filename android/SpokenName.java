package com.pavanxml.jarvisvoice;
import java.util.Locale;
final class SpokenName {
    private static final String WAKE="^hey (?:jarvis|jar (?:vis|vice|viz))\\b\\s*";
    static boolean hasWake(String s){return !s.equals(s.replaceFirst(WAKE,""));}
    static boolean answer(String text){
        String s=text.toLowerCase(Locale.ROOT).trim().replaceFirst("^hey[, ]+jarvis[, ]+","").replaceAll("[.!?]+$","");
        return s.matches("answer (?:the )?call");
    }
    static String extended(String wake,String full){
        if(!hasWake(wake))return null;
        String words=full.replaceFirst(WAKE,"").replaceFirst("^hey job is ","").trim();
        if(words.equals(full)||words.isEmpty())return "";
        String gated=wake.replaceFirst(WAKE,"");
        if(words.matches(".*\\b(?:not|don't|cancel|ignore|decline)\\b.*")||gated.matches(".*\\b(?:not|don't)\\b.*"))return null;
        if(answer(gated)||answer(words))return answer(gated)&&answer(words)?"answer call":null;
        if(gated.startsWith("call "))words=words.replaceFirst("^called ","call ");
        if(words.matches("^(?:call|find contact|phone|dial|text|message|open|launch|show|set|start|remind|add|remove|read|what|how|tell|play|pause|next|previous|turn|volume|search|directions|navigate|battery|weather|news|calculate|stop|cancel|whats app|send|mute|unmute|resume|good morning|morning briefing|remember|take a note|make a note|note down|wake me|check|look up|sms|increase|decrease|forecast|shopping list)\\b.*"))return words;
        return "";
    }
    // null ignores unrelated speech. An empty command hands off after the chime.
    static String wakeCommand(String line){
        String heard=line.trim().replaceFirst(WAKE,"");
        if(heard.equals(line.trim()))return null;
        if(heard.isEmpty()||heard.equals("stop")||answer(heard)||heard.matches("call (mom|dad)"))return heard;
        if(heard.matches("open (?:youtube|you tube|whats app|google|chrome)"))return heard;
        return null;
    }
    static String key(String s){return s.toLowerCase(Locale.ROOT).replaceAll("[^\\p{L}\\p{N}]","");}
    static String clean(String s){
        String name=s.toLowerCase(Locale.ROOT).trim().replaceAll("[?!.,]+$","")
            .replaceFirst("^(hey\\s+jarvis[, ]+)?(please\\s+)?(open|launch|start|find|search for)\\s+(the\\s+)?","")
            .replaceFirst("\\s+please$","").replaceFirst("\\s+app$","");
        return key(name);
    }
    static boolean time(String s){return s.matches("time|whattimeisit|whatisthetime|whatsthetime|tellmethetime");}
    static boolean date(String s){return s.matches("date|whatisthedate|whatdayisit|whatistodaysdate|whatsthedate");}
}
