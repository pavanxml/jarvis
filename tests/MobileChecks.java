package com.pavanxml.jarvisvoice;
public final class MobileChecks {
    static int count;
    static void check(boolean ok,String msg){
        if(!ok)throw new AssertionError(msg);
        count++;
    }
    static void matches(String text,String kind,int amount){
        DeviceRequest d=DeviceRequest.parse(text);
        check(d!=null&&kind.equals(d.kind)&&d.value==amount,text);
    }
    public static void main(String[] args){
        PhoneRequest r=PhoneRequest.parse("Hey Jarvis, call Alex’s mobile");
        check("Alex".equals(r.target)&&r.line.equals("mobile"),"mobile suffix");
        PhoneRequest.Matches found=new PhoneRequest.Matches(r);
        found.add("Alex Lee","2025550101","mobile");found.add("Alex","2025550102","work");
        found.add("Alexander","2025550103","mobile");
        check(found.choices().size()==1&&"Alex Lee".equals(found.choices().get(0).name),"line and whole word");
        found.add("Alex Liu","2025550104","mobile");
        check(found.choices().size()==2,"same first name");
        found.add("Alex","+1 202-555-0105","mobile");found.add("Alex","+12025550105","mobile");
        check(found.choices().size()==1,"prefer exact and deduplicate");
        found.add("Alex","2025550106","mobile");
        check(found.choices().size()==2,"same full names require disambiguation");
        check(PhoneRequest.option("option two",2)==1&&PhoneRequest.option("three",2)<0,"selection");
        check(PhoneRequest.parse("Find contact Priya").kind==PhoneRequest.Kind.LOOKUP,"lookup");
        check(PhoneRequest.parse("WhatsApp to Alex saying Call Mom").body.equals("Call Mom"),"whatsapp");
        check(PhoneRequest.parse("text Alex saying Meet at five").body.equals("Meet at five"),"sms");
        check(PhoneRequest.parse("Dial +1 202 555 0101").kind==PhoneRequest.Kind.DIAL,"dial");
        check(PhoneRequest.spokenNumber("two zero two five five five zero one zero one").equals("2025550101"),"spoken digits");
        for(String invalid:new String[]{"911","112","*123#","2025550101,123","1234567;567","55555","01**2025550101","123456789123456789"}){
            check(PhoneRequest.number(invalid).isEmpty(),invalid);
        }
        for(String bad:new String[]{"do not call Alex","Call Alex on WhatsApp","don't call Alex","answer call","hey john call Alex","cancel","redial"}){
            check(PhoneRequest.parse(bad)==null,bad);
        }
        for(String bad:new String[]{"yes","no","cancel","do not call","call Alex","yes call mom","answer the call","not now",""})
            check(!PhoneRequest.confirmsCall(bad),bad);
        check(PhoneRequest.confirmsCall("Yes, call."),"positive confirmation");
        check(SpokenName.answer("Hey Jarvis, answer call"),"answer");
        check(SpokenName.answer("Answer the call!"),"answer alternative");
        for(String s:new String[]{"don't answer call","Answer call tomorrow","answer","do not answer the call","call","answer call and call mum"})
            check(!SpokenName.answer(s),s);
        check(SpokenName.extended("hey jarvis answer call","hey jarvis don't answer call")==null,"negative second pass");
        check(SpokenName.extended("hey jarvis [unk]","hey jarvis answer call")==null,"answer needs both passes");
        check("answer call".equals(SpokenName.extended("hey jarvis answer call","hey jarvis answer the call")),"two passes");
        check("call alex".equals(SpokenName.extended("hey jarvis call [unk]","hey job is called alex")),"call two passes");
        matches("Set an alarm for 7 AM","alarm",420);
        matches("Set an alarm for seven a m","alarm",420);
        matches("Set an alarm for 12:30 p.m.","alarm",750);
        matches("set an alarm for 12 am","alarm",0);
        matches("set an alarm for 15:30","alarm",930);
        matches("remind me to stretch in ten minutes","timer",600);
        matches("remind me to call Alex at 5 PM","alarm",1020);
        matches("Set a timer for 30 seconds","timer",30);
        matches("set a five minute timer","timer",300);
        matches("set timer for 0 seconds","badTime",0);
        matches("set alarm for 7","badTime",0);
        matches("set alarm for 33:12","badTime",0);
        matches("add apples to my shopping list","add",0);
        matches("read my shopping list","list",0);
        matches("remove apples from my shopping list","remove",0);
        matches("volume down","quieter",0);
        matches("Set volume to 40%","volume",40);
        matches("what is my battery level","battery",0);
        matches("pause music","pause",0);
        matches("play music","play",0);
        matches("next track","next",0);
        matches("Hey Jarvis, good morning","briefing",0);
        matches("Start my day","briefing",0);
        matches("remember that the car is in section four","note",0);
        matches("read my last note","readNote",0);
        matches("open my calendar","calendar",0);
        matches("Open contacts","contacts",0);
        matches("Open phone","dialer",0);
        matches("Open phone settings","settings",0);
        matches("Show volume settings","sound",0);
        matches("Open brightness settings","display",0);
        matches("weather in Chennai","weather",0);
        matches("Weather in Chennai tomorrow","weather",1);
        for(String s:new String[]{"next reel","move that reel","skip this reel","change the reel","next real","swipe up","scroll down","next short","next video","please go to the next reel","could you change the reel please"}){
            matches("Hey Jarvis, "+s,"reelNext",0);
            check(s.equals(SpokenName.wakeCommand("hey jarvis "+s)),s);
            check(s.equals(SpokenName.extended("hey jarvis [unk]","hey jarvis "+s)),s);
        }
        for(String s:new String[]{"previous reel","previous short","swipe down","scroll up","go back to the previous reel"})matches(s,"reelPrevious",0);
        for(String s:new String[]{"next song","change the song","skip this track","next episode","play the next song","skip it"})matches(s,"next",0);
        matches("play the previous track","previous",0);
        matches("pause the podcast","pause",0);
        matches("resume the music","play",0);
        matches("play jazz radio","music",0);
        matches("play a science podcast","music",0);
        matches("what is gravity","knowledge",0);
        matches("why is the sky blue","gemini",0);
        matches("ask gemini how to learn french","gemini",0);
        matches("traffic to Mumbai","traffic",0);
        matches("show the latest news","search",0);
        matches("turn on the lights","home",1);
        matches("switch the fan off","home",0);
        matches("turn the air conditioner on","home",1);
        matches("turn off my television","home",0);
        matches("show my cameras","homeDashboard",0);
        matches("show my amazon orders","orders",0);
        matches("create a meeting tomorrow at 3 PM","event",2340);
        matches("schedule meeting called team sync tomorrow at five thirty pm","event",2490);
        matches("create an event","event",-1);
        matches("start my study routine","focus",0);
        matches("good night","bedtime",0);
        matches("how do I make chai","reply",0);
        matches("recipe for upma","search",0);
        matches("tell me a bedtime story","story",0);
        matches("tell me a joke","joke",0);
        matches("roll the dice","dice",0);
        matches("give me a fact","fact",0);
        matches("flip a coin","coin",0);
        check("200".equals(DeviceRequest.parse("Calculate twenty five times eight").label),"spoken math");
        check("480 milliliters, using a 240 milliliter cup.".equals(DeviceRequest.parse("convert two cups to milliliters").label),"kitchen conversion");
        check(DeviceRequest.parse("five divided by zero").label.contains("zero"),"division");
        for(String s:new String[]{"turn off the alarm system","buy a book","purchase a phone","unlock the door","don't skip this reel","change the song and call mom","don't change this song","hey john next reel","swipe up twice","show my password","what is my password","change the channel","answer the call","tell me my phone number"}){
            check(DeviceRequest.parse(s)==null,s);
            check(SpokenName.wakeCommand(s)==null,s);
        }
        check(SpokenName.extended("hey jarvis do not change the song","hey jarvis change the song")==null,"gate negation");
        check(SpokenName.extended("hey jarvis next reel","hey jarvis don't skip this reel")==null,"full negation");
        for(String app:new String[]{"com.instagram.android","com.google.android.youtube","com.facebook.katana"})check(DeviceRequest.reelApp(app),app);
        for(String app:new String[]{null,"","com.android.settings","com.instagram.android.fake","com.android.chrome"})check(!DeviceRequest.reelApp(app),app);
        AssistantSkills.Conversation c=new AssistantSkills.Conversation();
        String question=c.local(DeviceRequest.parse("quiz me"),100);
        String[] tokens=question.split(" ");
        int solution=Integer.parseInt(tokens[2])+Integer.parseInt(tokens[4].replace("?",""));
        check(c.local(DeviceRequest.parse("my answer is "+solution),110).startsWith("Correct"),"quiz");
        check(c.local(DeviceRequest.parse("my answer is "+solution),120).contains("start"),"no replay");
        c.remember("A test",0);
        check(c.local(DeviceRequest.parse("repeat that"),1).equals("A test"),"repeat");
        check(!c.local(DeviceRequest.parse("repeat that"),90001).equals("A test"),"expiry");
        for(String q:new String[]{"set volume to 120%","add apples from my shopping list","don't set a timer for 7 seconds","call Alex"})
            check(DeviceRequest.parse(q)==null,q);
        System.out.println(count+" mobile command and safety checks passed.");
    }
}
