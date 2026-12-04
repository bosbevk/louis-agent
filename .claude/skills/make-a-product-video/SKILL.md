---
name: make-a-product-video
description: Makes a short product video from a script, as a video producer would, with a story, the brand, sound and captions. Use when Louis asks for a product video, a promo, a demo film, a launch or concept video, or says a video is boring or has bad sound. Holds the research first, the four beats and their timing, the script and its word limit, what may be shown as real, the sound mix with its levels, the brand in motion, how it is recorded here, and the checks before it is shown. A still picture is design-a-graphic's, and where the video is advertised is plan-the-marketing's.
---

# Make a product video

A product video answers one question for a stranger in about a minute: what is this, and why would I want it?
It is for any product of ours: an app, a site, the framework, a device, a service. It is written before it is
drawn. Six stops come first.

1. **The script comes first, and Louis sees it before a frame is made.** Every guide read asks for it (Shopify:
   "write out every word that will be spoken"). A film remade three times costs more than a script read once.
2. **Nothing is shown as real that is not.** A drawing is labelled a concept, a render is labelled a render, and
   a product that is not built says so on screen. Kickstarter: "Your project video is not a commercial."
3. **Real pictures and real sound are asked for, never faked.** Louis, 2026-12-04: "the image must be real not
   animated looking", and of generated tones, "the sound you made is shitty". What can't be made well here
   (a voice, footage, recorded sound) is named at the start with who must supply it (*What this machine can make*).
4. **It works with the sound off, and it has sound.** Every line that matters is on screen as a caption, and the
   film still has music and effects (Louis, 2026-12-04: "we must be able to hear also").
5. **The brand is in it from the first second.** Its colours, type and mark from the product's brand guide, and a
   product with no brand gets one first through `/design-a-graphic` (Louis, 2026-12-04: "brand it first").
6. **Between one and two minutes, under 250 words.** Wistia: "Keep it between 1-2 minutes", "Keep your script
   under 250 words". Shorter only for an advert, which is `/plan-the-marketing`'s to ask for.

## The steps

1. **Read what we have.** Project memory for the product's brand, its picks and earlier cuts, then the product's
   study or plan for what it does and what is not built.
2. **Research that day** where the subject is outside the repo: one or two strong videos of the same kind of
   product on the makers' own pages, and a guide's page if a rule here is in doubt. Name what was read.
3. **Say who watches and what they should do after.** One viewer, one action. That action is the call to action.
4. **Write the script in four beats** (*The four beats*), as a table: time, what is seen, the caption, what is
   said, the sound. Read it aloud once, as Wistia and Shopify both ask.
5. **List what each shot needs and where it comes from**: Louis's own photos or clips, a render of the real
   model, a screen recording of the real page, a drawing. A stock picture is shown to him with its source and
   licence before it is used. Ask for what only he can give in one message, as a numbered list.
6. **Show Louis the script and the list, and wait** (stop 1). A choice it turns up is `/put-a-finding`'s.
7. **Build it** as one page with a timeline, recorded as *How it is recorded here* says.
8. **Mix the sound** to the levels in *The sound*.
9. **Watch the whole film**, frame by frame at each beat, and run the *Checks*.
10. **Hand it over** with what is real, what is drawn and what is still missing.

## The four beats

Wistia's order for an explainer, with its timing. Shopify and Vimeo agree on the first and the last.

| Beat | By | What it does |
|---|---|---|
| The problem | 0 to 20 s | One problem the viewer knows, said to them. Vimeo: "Present a problem up front." The product is seen early (Wistia) |
| The answer | by 30 s | The product and its name, in "one succinct sentence" (Wistia) |
| How it works | 30 s on | The product in use, step by step. Kickstarter: "Show, don't tell." A feature is shown doing its job, never listed |
| The call | last 5 to 10 s | The mark, the line, and the one thing to do next. Shopify's end screen: logo, tagline, website |

A change on screen every three to five seconds keeps it from dragging: a cut, a move, a new caption. That number
is ours, not a source's.

## What "how it works" shows, by kind of product

| The product | The third beat shows | Made from |
|---|---|---|
| An app or a site | One job done from start to end on the real screens, the taps and clicks seen | A screen recording of the running product |
| The framework, or anything a developer uses | The few lines a developer writes, then what runs because of them | The real code and the real program's output |
| A device | It in its place, doing its job, then how it is put together, part by part, each named as it lands | Photos or clips of it, or a render of its model |
| A service | One customer's path: what they ask, what they get, how long it took | Real screens and real messages, names removed |

A product that is two of these, such as a device with an app, shows the person's side first and the insides second.

## The sound

Three layers, in this order of importance: the voice, the effects that belong to what is seen, the music.

- **Levels.** The whole mix peaks under -6 dB (Epidemic Sound: "under -6dB"; Descript: "peak around -6dB"). A
  voice sits near -12 dB, or -16 LUFS averaged (Descript). Music drops under the voice whenever it speaks
  (both call it ducking). Check it once on a phone's speaker, as Epidemic Sound asks.
- **An effect is tied to something seen**: a tap, a light, a knock. An effect with nothing on screen is noise.
- **Music sets the pace** (Wistia). One piece for the whole film, and licensed for commercial use (Shopify).

## What this machine can make

Read 2026-12-04 in a cloud thread, after Louis opened the environment's network. Check it again at step 5, since
a thread on a closed network can make none of the first three, and say so to Louis before the film is made.

| Wanted | Here | So |
|---|---|---|
| A voice-over | Yes: `pip install piper-tts` and a voice from `huggingface.co/rhasspy/piper-voices` (British `alan` for a narrator, `cori` for a second voice) | Said to be a computer voice. A brand name it cannot say is spelt for it, or Louis records that line |
| Real footage or photos | Photo sites answer a browser, not the shell | Louis uploads them, or they are fetched through the browser tools and shown to him first |
| Recorded sound and music | freesound.org answers; a download needs an account | Louis uploads a licensed track, or the music is made in code and said to be |
| A 3D shot of a part or a scene | Yes: `pip install bpy` is Blender as a Python library; a script builds the scene and Cycles renders it, slowly on a cloud thread's processor | Labelled a render. A long or lifelike shot renders on Louis's PC, on his word |
| A screen recording of our page | Yes, with Playwright | The real page, running |

Mix a voice over music by its envelope: the music drops to about a third while the voice speaks.

## How it is recorded here

One HTML page at 1920 by 1080 holds every scene and a timeline started by `window.start()`. Playwright's
`recordVideo` records it, and `ffmpeg` turns the WebM into an MP4 with the sound track
(`-c:v libx264 -pix_fmt yuv420p -r 30 -c:a aac`). The sound is one WAV on the same timeline, shifted by the
recording's lead-in, which is measured, not guessed. A clip that is already a video is joined with ffmpeg's
`concat`, both at the same size and frame rate. The page, the script, the sound script and the film live
together in `/mnt/project-files/designs/{product}/`.

## Checks

- The first twenty seconds name a problem and show the product.
- Read with the sound off, the captions alone tell the story.
- Nothing drawn or rendered is unlabelled, and nothing not built is shown as working.
- The mix peaks under -6 dB, and nothing clips. A thread cannot hear, so the proof is measured: the peak and the
  loudness read with ffmpeg's `ebur128`, and a frame pulled at each effect's time shows what it belongs to.
  Say to Louis that it was measured and not heard.
- Every colour, the type and the mark are the brand's.
- The length is between one and two minutes, and the script is under 250 words.
- Every shot was looked at as a frame before the film was sent.

## Handing it over

The reply gives the film, its length, what is real in it and what is drawn, what is still missing and who
supplies it. Save the brand picks, the script and where the files are to project memory.

## An example

One product, a device with a wall panel: the Nagwag concept film of 2026-12-04. Its first cuts were built before any script: a drawn panel with generated
tones. Louis sent them back three times: the picture "must be real not animated looking", the sound was bad,
and the whole "looks boring". The cut that followed this skill started from a script in four beats (a yard at
02:14 and an alarm that can't tell a cat from a man, the name, three moments on the panel, the unit put together
part by part, the mark), was branded in the watching moon's night blue and amber, carried every line as a
caption, and said on screen that nothing in it was built. It still had no voice and no real footage, and the
hand-over said so, with the four photos asked of him.

## References

- Wistia, [Explainer videos, explained](https://wistia.com/learn/marketing/explainer-videos): the four beats,
  the timing, 1 to 2 minutes, 250 words
- Wistia, [Product video best practices](https://wistia.com/blog/product-video-best-practices): the product
  early, music sets tone and pace, few colours
- Kickstarter, [How to tell your product story](https://updates.kickstarter.com/how-to-launch-a-product-on-kickstarter-part-2-how-to-tell-your-product-story/):
  show, don't tell; not a commercial; show the process
- Shopify, [Product videos](https://www.shopify.com/blog/product-video): the hook, the script written out, the
  end screen, licensed audio
- Vimeo, [How to make product videos](https://vimeo.com/blog/post/how-to-make-product-videos): the problem up
  front, the call to action
- Epidemic Sound, [How to get the volume right](https://epidemicsound.com/blog/how-to-get-the-volume-right-in-your-videos)
  and Descript, [Audio levels for video](https://www.descript.com/blog/article/how-to-set-the-perfect-audio-levels-for-video):
  the levels. No page read gave a rule for captions with the sound off, so stop 4 is ours and Louis's
- `/design-a-graphic` for the brand and a still, `/write-the-copy` for the words, `/plan-the-marketing` for
  where it runs
