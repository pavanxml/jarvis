# JARVIS for Windows

## Start talking

1. Choose **JARVIS for Windows** from the Start menu or open **JARVIS-Windows.exe** on a 64-bit Windows PC with .NET Framework 4.8, an English Windows desktop speech recognizer and a microphone. No installer, administrator rights, Chrome extension or ChatGPT account is required for local commands.
2. Choose **Test voice** to hear a short greeting. This turns on **Spoken replies**. Choose **Enable Hey Jarvis** once. When you see **Waiting for Hey Jarvis**, say “Hey Jarvis” and wait for “Yes?” Then ask “Can you hear me?” You can also say “Hey Jarvis, what time is it?” in one go.
3. Leave JARVIS open or minimized and switch to the app you want to control. Start each command with “Hey Jarvis”. The app waits for a pause before acting. It gives an incomplete command such as “open” extra time. If asked to repeat, say the entire command.
4. **Ctrl + Alt + J** listens once when the mic is off. **Ctrl + Alt + X** cancels pending work, stops speech and turns off the microphone. You can also say “Hey Jarvis, stop listening” while waiting, or close the app. Stopping cannot undo an action already performed.

While listening, a small JARVIS bar stays at the top of the active screen, including when the main window is minimized. Its bars react to audio. Drag it sideways to uncover a tab, click its name to restore the main window, or click the red stop button to turn off the microphone. After a stop, the bar shows **Mic off** for seven seconds. Click it to reopen JARVIS and choose **Enable Hey Jarvis** to resume. Switching apps between commands changes the target. Keep the chosen window in front while a command is running.

**Listening paused** means Commands or a full answer is open. Closing it resumes an already enabled session. **Reconnecting mic** means Windows interrupted input. JARVIS discards any unfinished command and retries the default microphone after a short delay, up to 30 seconds between attempts. **Stop listening** or **Ctrl + Alt + X** cancels retries. Closing the app ends the session. On the next launch, choose **Enable Hey Jarvis** once.

When you enable the mic, **Auto gain on** means JARVIS boosts quiet speech in memory. The bar shows input activity, then **Checking words…** or **Missed wake word**. If the first recognizer misses the wake phrase, a second on-device check can start a conversation. An uncertain wake by itself cannot click, type or open an app. A microphone that cannot provide the enhanced input format uses Windows input instead.

The optional personal wake detector uses the same microphone while hands-free listening is enabled. It checks for “Hey Jarvis” every 160 milliseconds, even while a previous sound is being processed. When it hears the name, the bar shows **Hey Jarvis · Listening**. A short in-memory buffer keeps the beginning of the command. The detector stops with the microphone. It does not save recordings or change Windows sound settings.

A strong acoustic match and an independent transcription naming a supported app can recover a missed launch request. JARVIS can also recover the request if both recognizers agree on the destination and the second hears the full wake phrase. Conflicting credible destinations require a fresh command.

If you hear nothing from **Test voice**, check the output device and volume for JARVIS in **Windows Settings → System → Sound → Volume mixer**. If the microphone percentage stays at zero while you speak, check **Sound → Input** and **Privacy & security → Microphone**. After changing your input device, stop listening and enable it again.

Try “Hey Jarvis, please open YouTube” or “Hey Jarvis, can you open Google Chrome for me?” Short commands use the built-in English recognizer. For dictation or uncertain wording, **Checking words…** means JARVIS is checking that phrase again with an offline English model. This can take an extra second or two. Speech goes through memory and is never written to a recording or sent to a speech service. If you see **Please repeat**, say the whole command again. Give one request at a time and review drafts before sending.

## Commands to try

| Say “Hey Jarvis…” | What to expect |
| --- | --- |
| Can you hear me? | Checks the wake phrase and spoken reply without contacting a service. |
| Describe this window | Asks to read the active app, then speaks a short explanation. |
| Preview click the Home button | Checks which control matches without clicking. |
| Do this click the Home button | Shows the app name and request for review. Choose **Run once** to perform the action. |
| Open Notepad | Launches the Windows editor. Calculator, Paint, File Explorer and Settings also work. |
| Open File Explorer | Opens the Windows file browser. Say “Hey Jarvis, open File Explorer” in one sentence or wait for “Yes?” after the wake phrase. |
| Type hello, how are you | Types into a focused, editable field. Review the result and send it yourself. |
| Open Notepad and type hello world | Creates a new tab in Windows 11 Notepad or opens a fresh classic Notepad process. JARVIS checks for a blank editor before writing and verifies the text afterward. |
| Open Word and write good morning | Creates a new unsaved Word document and verifies the text. Requires Microsoft Word for Windows. You can also say “Open Microsoft Word and type …”. |
| Show numbers | Labels up to 20 accessible controls in the active window for 25 seconds. Then say “Hey Jarvis, click number one”. |
| Click Home | Uses a unique accessible control name. Some controls need review. Sensitive actions such as Send or Delete are excluded. |
| Read selected text | Reads up to 900 characters through Windows speech. Enable spoken replies first. |
| Scroll up or scroll down | Scrolls the focused area where supported. |
| Next tab, previous tab, new tab, go back or go forward | Uses the active supported browser. |
| Open YouTube or open WhatsApp | Opens the service in the default browser. |
| Open Spotify | Opens the Spotify web player. You may need to sign in to play music. |
| Play any song in YouTube | Opens a music video directly and requests playback. “Play a song on YouTube” also works. |
| Search for train times or search YouTube for guitar lessons | Sends just the search query to the chosen website. |
| Play music, pause music, next song, previous song, volume up or volume down | Asks Windows to control the active media player or sound. |
| Help | Pauses listening while the command guide is open. |

Chrome, Edge, Firefox, registered Office apps and other built-in destinations can open directly. Say **“Hey Jarvis, show installed apps”** or choose **Apps** to search for other programs. “Open” with an unfamiliar name and “Run” with an app name open this list for review. Check the executable path before confirming. JARVIS reads registered app paths and local Start menu shortcuts that point directly to an EXE without arguments. Store apps and shortcuts that require special arguments may be missing. You can also choose a trusted EXE from a local drive.

For commands that interact with another window, keep that window in front. Password fields, terminals, elevated apps, some web editors, games and custom controls may be unavailable. If a command is missed, check the default input device, desktop microphone permissions and English speech installation.

## Code Studio

1. Say **“Hey Jarvis, write a Python program to add two numbers”** or choose **Code**, select a language, describe your program and choose **Generate**. For an existing file, say **“Hey Jarvis, run a program”** and select the source. JARVIS pauses listening during review.
2. Check the source and the **Input** box. The addition example uses two numbers separated by a space. With `12 30`, the result is 42. Change the numbers to try another calculation.
3. Choose **Run once** and confirm only if you trust the displayed code. Read **Output** for results or errors. Use **Stop** to interrupt a run. **Save as** saves your source separately. Closing the editor without saving can discard your changes.

The EXE includes two starter programs for “print hello world” and “add two numbers”. Other requests use the local AI installation. The model may produce incorrect or incomplete programs. It receives the prompt and language only. JARVIS does not automatically execute model output or pass speech to a shell.

| Single-file console programs | Windows tools |
| --- | --- |
| Python (.py) | Python 3 installed in the standard per-user or Program Files location. Isolated mode excludes site packages. |
| JavaScript (.js) and TypeScript (.ts) | Node.js 24 in Program Files. TypeScript runs with erasable types and no type checking. |
| Java (.java) | A JDK with source-file support, such as JDK 21. Use class Main. |
| C# (.cs) | The .NET Framework C# compiler. Use C# 5 syntax and a Main method. |
| Go (.go) | Go in Program Files. Use package main and the standard library. |

**Only run trusted code.** Programs run as your Windows user and can read or modify files and use the network. JARVIS uses a temporary working directory and process limits. These do not provide a security sandbox. The editor accepts up to 64,000 characters of source and 4,096 characters of standard input. Runs have a 15-second limit and an output limit of 24,000 characters. The initial Go compile may take up to 90 seconds. Use your IDE for projects with several files, dependencies, interactive input or long-running services.

After compiling the tests, run `./checks/windows/JarvisTests.exe --programs` for the installed language tools and `./checks/windows/JarvisTests.exe --coding` for generated voice samples. The latter processes speech without executing code.

## JARVIS on-device AI

These voice commands use local AI without a subscription or a cloud account.

* Say **“Hey Jarvis, ask what makes a rainbow.”** JARVIS answers your question without looking at your screen. It has no live web information and can make mistakes.
* Say **“Hey Jarvis, guide me through this window.”** Use this with another app in front. JARVIS shows the application and question before it captures anything. **Cancel** is the default. Choose **Allow once** for this question. Keep the app in front until the answer arrives. Screen guidance can take a minute or longer on a CPU.

* **“Hey Jarvis, preview …”** checks a task without applying it. **“Hey Jarvis, do this …”** requests a task in the selected app. A named click uses Windows accessibility when the control matches exactly. Other tasks can use the local screen model, which may click or type after you choose **Run once**. Read the request before you approve it and check the result. Use **Ctrl + Alt + X** to cancel. Screen guidance and previews do not grant action permission.

Different apps expose different controls. A private window can still contain sensitive information. Keep any sensitive, destructive, or payment steps manual. Close private content before approving screen access. The assistant cannot operate on the Windows lock screen or secure desktop, and some full-screen apps may cover the top bar.

The speech recognizer, AI model, and screen guide run on this PC. The model loads on demand and shuts down at the end of the request. The screen guide can see screenshots and accessible text from other windows of the selected app. Close private documents first. Don’t dictate secrets. The question may appear in local process arguments. JARVIS keeps no recording or transcript history. Websites opened by voice use their own network connections.

## Installation and tests

Run `./windows/install-accent.ps1` from the repository to install the optional [Vosk Indian English model](https://alphacephei.com/vosk/models) and its Windows helper. While hands-free listening is on, it checks the same microphone stream for “Hey Jarvis” every 160 milliseconds. A possible wake phrase interrupts an older background check. JARVIS still checks the complete request before acting. The helper also checks individual YouTube and Spotify requests up to eight seconds long. Audio and transcripts stay in memory.

For “any song”, JARVIS starts at a random point in a rotation of four videos. These are [ButtaBomma](https://www.youtube.com/watch?v=zXWJLEE7LeI), [Ilahi](https://www.youtube.com/watch?v=fdubeMFwuGs), [A Sky Full of Stars](https://www.youtube.com/watch?v=VPRjCeoBqrI) and [Naatu Naatu](https://www.youtube.com/watch?v=4_eEgJhsBMo). If playback is blocked by the browser, press Play on the video. For a particular song, say “Hey Jarvis, search YouTube for” followed by its title.

Run `./checks/windows/JarvisTests.exe --music` and `./checks/windows/JarvisTests.exe --music-room` after compiling the tests. Use `--music-stream` to feed the noisy speech through the installed listeners in real time. These checks verify the destination, spoken reply and return to listening. They leave the browser and speakers alone.

Use `./checks/windows/JarvisTests.exe --regional` after compiling the tests. The checks include generated voices asking to open YouTube, changing the name or destination, leaving out the wake phrase and asking JARVIS **not** to open YouTube.

For personal, noncommercial use, `./windows/install-wake.ps1` installs the optional detector locally. This helper uses the .NET 7 SDK and the Windows ONNX runtime. Its models are licensed separately under CC BY-NC-SA 4.0, see [the model notice](wake/NOTICE.txt). They are excluded from the regular installer. After compiling the tests, use `./checks/windows/JarvisTests.exe --acoustic` to check the detector and command recovery.

After building the tests, use `./checks/windows/JarvisTests.exe --session` to simulate lost input, stale callbacks, closing dialogs, explicit stops and one-shot listening without using a real microphone.

Run `./checks/windows/JarvisTests.exe --stream` with the staged wake detector to test real-time, simulated microphone frames with and without the wake phrase. This test leaves the microphone and browser alone.

Use `./checks/windows/JarvisTests.exe --explorer` for the equivalent File Explorer check. It verifies the Windows destination, speech output and return to listening without opening any folders.

Say **“Hey Jarvis, open YouTube”** while another app is in front. Keep JARVIS running with listening enabled and **Spoken replies** checked. The bar shows **Opening YouTube** and Windows opens the site in the default browser. The acknowledgement means Windows accepted the request. The website may still be loading.

To check voice recognition separately from microphone input, stop listening, leave **Spoken replies** on and open **Commands**. JARVIS minimizes and checks a computer-generated voice sample in memory. A successful test opens the selected destination and speaks the result. **Test song** may play music. **Test Word draft** and **Test Notepad draft** each request a new, unsaved document with “hello world”. The microphone stays off until you choose **Enable Hey Jarvis** again.

Run `./checks/windows/JarvisTests.exe --writing` to test the same draft requests with generated voices without launching Word or Notepad.

Run `./checks/windows/JarvisTests.exe --youtube` after compiling the tests to check the command at normal and quiet levels and with a pause after “open”. The test checks for one YouTube destination, the caption, synthesized reply and return to listening. It keeps the audio in memory and leaves browser tabs alone.

Use `./checks/windows/JarvisTests.exe --trailing-noise` to check whether a short burst of noise after the command interrupts recognition.

Run `./checks/windows/JarvisTests.exe --room` for a second pass with the installed English voices at three speeds, simulated fan noise and a short echo. These tests use synthesized speech. Check the physical microphone separately by speaking from another application.

After building the test executable, run `./checks/windows/JarvisTests.exe --quiet` to check the microphone processing and bar captions at low volume. Run `./checks/windows/JarvisTests.exe --pauses` to check a question with 320, 600 and 1050 ms gaps after “Hey Jarvis”. These tests use locally installed English voices and the local speech model. They do not open other apps or perform the commands.

The Windows Start menu entry is **JARVIS for Windows**. The installed application and local components live under `%LOCALAPPDATA%\Programs\Jarvis`. The desktop executable alone does not include the AI files. Keep the component folders and their original licenses together. The package does not start automatically at sign-in. The build is unsigned.

From the JARVIS repo in PowerShell, run `./windows/install.ps1` for a current-user installation. It verifies pinned packages and model checksums. A new installation downloads about 1.6 GB. Run `./windows/build.ps1 -Test` for the speech and desktop tests. Run `./windows/build.ps1 -TestAI` with the installed components to exercise both AI modes. The AI test uses its own temporary window and approves screen processing only for that test window. Leave the test window in front while the checks run. The tests use synthetic speech and in-memory audio, without using the physical microphone. The hardware microphone and speaker still depend on your Windows settings.
