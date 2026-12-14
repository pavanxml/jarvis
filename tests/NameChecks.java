package com.pavanxml.jarvisvoice;
public class NameChecks {
    public static void main(String[] args) {
        String[][] phrases={
            {"open WhatsApp","whatsapp"},{"Hey Jarvis, open Camera","camera"},
            {"Google Maps","googlemaps"},{"open You Tube please","youtube"},
            {"launch the Calculator app","calculator"},{"stop listening","stoplistening"},
            {"what time is it?","whattimeisit"},{"What is the date?","whatisthedate"},
            {"Don't open YouTube","dontopenyoutube"},{"Chrome","chrome"}};
        for(String[] row:phrases)if(!SpokenName.clean(row[0]).equals(row[1]))throw new AssertionError(row[0]);
        if(!SpokenName.time(SpokenName.clean("What time is it?")))throw new AssertionError();
        if(!SpokenName.date(SpokenName.clean("What's the date?")))throw new AssertionError();
        for(String sample:new String[]{"hey jarvis open youtube","hey jar vis open you tube","hey jar vice open you tube"})
            if(!"youtube".equals(SpokenName.clean(SpokenName.wakeCommand(sample))))throw new AssertionError(sample);
        for(String noise:new String[]{"open youtube","hey john","hey jarvis [unk] open youtube","hey jarvis open","jarvis open google"})
            if(SpokenName.wakeCommand(noise)!=null)throw new AssertionError(noise);
        if(!"".equals(SpokenName.wakeCommand("hey jarvis")))throw new AssertionError();
        System.out.println("Passed 21 Android speech checks");
    }
}
