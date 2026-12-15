package com.pavanxml.jarvisvoice;

import java.util.Locale;
import java.util.regex.*;
import java.util.concurrent.ThreadLocalRandom;
import java.text.DecimalFormat;
import java.text.DecimalFormatSymbols;

// Shared by the activity and background service. Parsing never performs an action.
final class AssistantSkills {
    static boolean quick(String words){
        return words.matches("what time is it|tell me a joke|good morning|hello");
    }
    static boolean recognizes(String words){
        return quick(words)||words.matches("(?:hi|hello|are you there|good evening|good night|another question|next question|my answer is .+|the answer is .+|quiz me|repeat that|help|joke|bedtime story|family quiz|recipe for .+)");
    }
    static DeviceRequest answer(String words){return new DeviceRequest("reply",0,words);}
    static DeviceRequest parse(String s){
        if(s.matches("hello|hi|hey|are you there|how are you|good evening"))return answer("I'm here. What can I do for you?");
        if(s.matches("what is your name|what's your name|who are you"))return answer("I'm Jarvis, your voice assistant.");
        if(s.matches("help|what can you do|what can i ask you"))return answer("Try change the song, set a timer, quiz me, or good morning. Check the command guide in Settings for more.");
        if(s.matches("repeat that|say that again|repeat your answer"))return new DeviceRequest("repeat");
        if(s.matches("roll (?:a |the )?(?:die|dice)"))return new DeviceRequest("dice");
        if(s.matches("flip (?:a |the )?coin|toss a coin"))return new DeviceRequest("coin");
        if(s.matches("tell (?:me |us )?(?:a |another )?(?:funny )?joke|joke|make me laugh"))return new DeviceRequest("joke");
        if(s.matches("(?:tell (?:me |us )?(?:a )?)?(?:bedtime |short )?story"))return new DeviceRequest("story");
        if(s.matches("play a game|(?:start (?:a |the )?|play (?:a )?)?(?:family |math |kids )?quiz|quiz me|another question|next question"))return new DeviceRequest("quiz");
        Matcher m=Pattern.compile("(?:(?:my |the )?answer is )([a-z0-9 ]{1,25})").matcher(s);
        if(m.matches())return new DeviceRequest("quizAnswer",0,m.group(1));
        if(s.matches("good night|start (?:my )?bedtime routine"))return new DeviceRequest("bedtime");
        if(s.matches("start (?:my )?(?:study|focus) (?:routine|session)|focus mode"))return new DeviceRequest("focus");
        if(s.matches("what is the capital of india|what's the capital of india"))return answer("New Delhi is the capital of India.");
        if(s.matches("how many planets (?:are there )?in (?:our |the )?solar system"))return answer("There are eight planets in our solar system.");
        if(s.matches("(?:give me a |tell me a |share a )?(?:fun |science )?fact"))return new DeviceRequest("fact");
        s=s.replaceAll("(?<=\\d)([+*/-])(?=\\d)"," $1 ");
        m=Pattern.compile("(?:what is |what's |calculate |how much is )?([a-z0-9]+(?: [a-z]+)?) (plus|minus|times|multiplied by|divided by|[+*/x-]) ([a-z0-9]+(?: [a-z]+)?)").matcher(s);
        if(m.matches()){
            int a=number(m.group(1)),b=number(m.group(3));
            if(a>=0&&b>=0){
                double n;
                switch(m.group(2)){
                    case "+":case "plus":n=a+b;break;
                    case "-":case "minus":n=a-b;break;
                    case "/":case "divided by":if(b==0)return answer("You can't divide by zero.");n=(double)a/b;break;
                    default:n=(double)a*b;
                }
                return answer(decimal(n));
            }
        }
        m=Pattern.compile("(?:convert |how many )?([a-z0-9]+(?: [a-z]+)?) (kilometers?|miles?|cups?|teaspoons?|tablespoons?|liters?|kilograms?|hours?) (?:to|in) (miles?|kilometers?|milliliters?|teaspoons?|tablespoons?|grams?|minutes?)").matcher(s);
        if(m.matches()){
            int n=number(m.group(1));
            String pair=m.group(2).replaceFirst("s$","")+"/"+m.group(3).replaceFirst("s$","");
            double factor;
            switch(pair){
                case "kilometer/mile":factor=0.621371;break;
                case "mile/kilometer":factor=1.609344;break;
                case "cup/milliliter":factor=240;break;
                case "tablespoon/teaspoon":factor=3;break;
                case "teaspoon/tablespoon":factor=1.0/3;break;
                case "liter/milliliter":case "kilogram/gram":factor=1000;break;
                case "hour/minute":factor=60;break;
                default:return null;
            }
            if(n>=0)return answer(decimal(n*factor)+" "+m.group(3)+(pair.startsWith("cup/")?", using a 240 milliliter cup.":"."));
        }
        m=Pattern.compile("(?:how (?:do i |to )(?:make|cook) |(?:find |show me |give me )?(?:a )?recipe for )(.{1,75})").matcher(s);
        if(m.matches()){
            switch(m.group(1)){
                case "rice":return answer("Rinse one cup of white rice. Add one and a half cups of water. Bring to a boil, cover and simmer on low for 15 minutes. Rest covered for 10 minutes, then fluff.");
                case "oatmeal":return answer("Simmer half a cup of rolled oats in one cup of water for about five minutes. Stir occasionally. Top with banana and cinnamon.");
                case "tea":case "chai":return answer("Boil half a cup of water with crushed ginger. Add a teaspoon of black tea and half a cup of milk. Simmer for two minutes, strain and sweeten to taste.");
                default:return new DeviceRequest("search",0,m.group(1)+" recipe");
            }
        }
        if(s.matches("(?:open|show|check|track|where are) (?:my )?(?:amazon )?orders?"))return new DeviceRequest("orders");
        if(s.matches("open (?:my )?(?:smart home|home assistant)|show (?:my )?(?:security )?cameras?|open (?:my )?(?:security )?cameras?"))return new DeviceRequest("homeDashboard");
        m=Pattern.compile("(?:turn|switch) (on|off) (?:the |my )?(lights?|fan|ac|a c|air conditioner|tv|t v|television)").matcher(s);
        if(m.matches())return home(m.group(2),m.group(1));
        m=Pattern.compile("(?:turn|switch) (?:the |my )?(lights?|fan|ac|a c|air conditioner|tv|t v|television) (on|off)").matcher(s);
        if(m.matches())return home(m.group(1),m.group(2));
        m=Pattern.compile("(?:add |create |schedule )(?:an? )?(?:calendar )?(?:event|meeting|appointment)(?: called| for| titled)?(?: (.{1,100}?))?(?: (today|tomorrow))? at (\\w+)(?::(\\d\\d)| (thirty|fifteen))? ([ap])\\.? ?m").matcher(s);
        if(m.matches()){
            int hour=number(m.group(3)),minute=m.group(4)!=null?number(m.group(4)):m.group(5)!=null?number(m.group(5)):0;
            if(hour<1||hour>12||minute<0||minute>59)return new DeviceRequest("badTime");
            String name=m.group(1);
            boolean tomorrow="tomorrow".equals(m.group(2))||"tomorrow".equals(name);
            if(name==null||name.equals("today")||name.equals("tomorrow"))name="Meeting";
            return new DeviceRequest("event",(tomorrow?1440:0)+(hour%12+(m.group(6).equals("p")?12:0))*60+minute,name);
        }
        if(s.matches("(?:add|create|schedule) (?:an? )?(?:calendar )?(?:event|meeting|appointment)"))return new DeviceRequest("event",-1,"");
        m=Pattern.compile("(?:what(?:'s| is) (?:the )?|check |tell me (?:the )?)?(?:weather|temperature|forecast) (?:in|for) ([\\p{L} .'-]{2,60}?)(?: (today|tomorrow))?").matcher(s);
        if(m.matches())return new DeviceRequest("weather","tomorrow".equals(m.group(2))?1:0,m.group(1));
        m=Pattern.compile("(?:show |check |how is |what is )?(?:the )?(?:traffic|traffic conditions)(?: (?:to|in|near) (.{1,75}))?").matcher(s);
        if(m.matches())return new DeviceRequest("traffic",0,m.group(1)==null?"":m.group(1));
        m=Pattern.compile("(?:play|listen to|put on|tune in to) (.{1,100})").matcher(s);
        if(m.matches()&&!m.group(1).matches(".*\\b(?:call|message|don't|not|cancel|reel|reels)\\b.*"))return new DeviceRequest("music",0,m.group(1));
        m=Pattern.compile("(?:ask gemini |gemini )(.{1,280})").matcher(s);
        if(m.matches())return new DeviceRequest("gemini",0,m.group(1));
        m=Pattern.compile("(?:who is|who was|what is|what are|explain|tell me about|define|wikipedia) (.{2,85})").matcher(s);
        if(m.matches()&&!SpokenName.date(SpokenName.clean(s))&&!SpokenName.time(SpokenName.clean(s))&&
            !m.group(1).matches(".*\\b(?:weather|news|traffic|forecast|my|me|time|your|password|pin|address|location|number|date|phone|message|contact|otp)\\b.*")&&
            m.group(1).matches("[\\p{L}0-9 .'-]+"))return new DeviceRequest("knowledge",0,s);
        if(s.matches("(?:why |when |where |how |can you explain |tell me why |what causes |what does |who invented |who wrote |write a |give me ideas |what happens |what would |can you tell me |explain why |what should |which |who won |what makes ).{2,240}")&&
            !s.matches(".*\\b(?:my|password|pin|address|location|number|date|phone|message|contact|otp|call|text)\\b.*"))return new DeviceRequest("gemini",0,s);
        return null;
    }
    private static DeviceRequest home(String name,String action){
        String domain=name.startsWith("light")?"light":name.equals("fan")?"fan":name.matches("tv|t v|television")?"media_player":"climate";
        return new DeviceRequest("home",action.equals("on")?1:0,domain);
    }
    static int number(String words){
        if(words.equals("one hundred"))return 100;
        String[] parts=words.split(" ");
        int tens=DeviceRequest.amount(parts[0]);
        if(parts.length==1)return tens;
        int units=DeviceRequest.amount(parts[1]);
        return tens>=20&&tens%10==0&&units>0&&units<10?tens+units:-1;
    }
    private static String decimal(double d){
        return new DecimalFormat("0.####",DecimalFormatSymbols.getInstance(Locale.ENGLISH)).format(d);
    }
    private static final String[] jokes={"Why did the bicycle take a nap? It was two tired.","What do clouds wear under their shorts? Thunderpants.","What has ears but cannot hear? A field of corn.","Why was the math book worried? It had too many problems."};
    private static final String[] facts={"An octopus has three hearts.","Venus takes longer to rotate once than to orbit the Sun.","Sound travels faster in water than in air."};
    private static final String[] stories={"A tiny cloud wanted to paint the sky. It practised every evening, catching a little sunlight in its edges. One day a child pointed up and said, look, a golden dragon. The cloud smiled and floated home.","A squirrel misplaced a shiny acorn. Every spring she searched. Years later she rested in the shade of a young oak and laughed. She had found her acorn at last."};
    private static String pick(String[] a){return a[ThreadLocalRandom.current().nextInt(a.length)];}
    static String fun(String kind){
        switch(kind){
            case "dice":return "You rolled "+ThreadLocalRandom.current().nextInt(1,7)+".";
            case "coin":return ThreadLocalRandom.current().nextBoolean()?"Heads.":"Tails.";
            case "joke":return pick(jokes);
            case "story":return pick(stories);
            case "fact":return pick(facts);
            default:return null;
        }
    }
    // A follow-up never implicitly turns into a device command or phone request.
    static final class Conversation {
        private String last;
        private int sum;
        private long expires,questionUntil;
        String local(DeviceRequest r,long now){
            if(r.kind.equals("repeat"))return now<expires&&last!=null?last:"Ask me a question first.";
            if(r.kind.equals("quiz")){
                int a=ThreadLocalRandom.current().nextInt(1,10),b=ThreadLocalRandom.current().nextInt(1,10);
                sum=a+b;questionUntil=now+90000;
                return "What is "+a+" plus "+b+"? Say Hey Jarvis, my answer is, then your number.";
            }
            if(r.kind.equals("quizAnswer")){
                if(now>=questionUntil)return "Say quiz me to start.";
                questionUntil=0;
                return number(r.label)==sum?"Correct! Say next question for another.":"The answer is "+sum+". Try another question.";
            }
            return r.kind.equals("reply")?r.label:fun(r.kind);
        }
        void remember(String answer,long now){last=answer;expires=now+90000;}
        void clear(){last=null;questionUntil=expires=0;}
    }
}
