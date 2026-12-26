# Musiki-Lyrics (ᴗ_ᴗ。)

Shows the lyrics of the song you are listening to on your Windows desktop, on top of the wallpaper and below your windows.
Words are colored as they are sung, and many of them come with a small animation of their own.

![Lyrics on the desktop: the word Paris raises the Eiffel Tower behind it](docs/screenshot.png)

| Word by word | Musiki, in the instrumental parts |
| --- | --- |
| ![The word rose with roses growing above it](docs/rose.png) | ![The character nodding to the beat](docs/musiki.png) |

## Features

- **Word by word or line by line**, colored in time with the singing
- **Over 100 word effects**, recognized in many languages: fire, rain, love, moon, letter, dice, Thor, Zeus... Naming a city such as Paris or Istanbul raises its landmark behind the word
- **Lyric motions** such as wave, arc, drum, depth and corner turn, and **outlines** such as neon, echo and highlighter that can be combined
- **Random looks**: font, size, motion, color, outline and outline color can each change with every word
- **Colors that adapt to the wallpaper**, or your own, with an eyedropper for picking one from the screen
- **Over 100 fonts** covering many scripts; Chinese and Japanese lines are divided into words too
- **Musiki** `(ᴗ_ᴗ。)`, a little character that nods to the beat in instrumental parts and watches your mouse while the music is stopped; click it to annoy it, circle the mouse quickly to make it dizzy, double-click it to quit
- **A small lyrics window** at the bottom right when another window covers the desktop (optional)
- Interface in **45 languages**

Some of the word effects:

![Some of the word effects](docs/effects.png)

The settings screen, with a live preview at the top:

<img src="docs/settings.png" alt="The settings screen" width="480">

## Supported players

Any player that reports its song to Windows: Spotify, Apple Music, iTunes, TIDAL, Deezer, Amazon Music, YouTube Music,
SoundCloud, VLC, foobar2000, MusicBee, AIMP, Winamp and others. In a browser, songs that report an album name
are accepted, and so are clips on YouTube Music once its tab has been in front; ordinary videos are ignored. Development and testing were done mostly with Spotify.

## Download

Get the zip from the [latest release](https://github.com/Melqor7/musiki-lyrics/releases/latest), extract all of it and start `Musiki-Lyrics.exe`.
The program is not signed, so Windows may show a warning the first time.

## Remove

Press **Remove the app** at the bottom of the settings. It deletes your settings, the saved lyrics and the startup shortcut, closes the program and opens its folder, which you can then delete yourself.

In versions without that button: turn off *Start with the computer*, quit, then delete the program's folder and `%LOCALAPPDATA%\Musiki-Lyrics`.

## Build and run

You need 64-bit Windows 10 or 11. There is nothing to install: the script uses the C# compiler that comes with Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
.\Musiki-Lyrics.exe
```

Keep the `fonts` folder next to `Musiki-Lyrics.exe`. `pack.ps1` builds the program and puts everything needed to run it into one zip file. Settings open from the tray icon or by starting the program again.
If the lyrics are early or late, press **Ctrl+Alt+Down** the moment a line starts to align them. **Ctrl+Alt+Up** hides the lyrics and brings them back.

## Privacy

- To find lyrics, the title, artist, album and duration of the song are sent to [lrc.red](https://lrc.red), [LRCLIB](https://lrclib.net) and [Lastwave Lyrics](https://clashgram.org). Nothing else is sent.
- To find the beat, the program listens to the audio Spotify plays. It is reduced to a few numbers on the spot and never saved or sent.
- To match its colors, it reads the wallpaper; the eyedropper takes one picture of the screen. Neither is saved.
- To tell a song on YouTube Music from an ordinary video, it looks at the titles of the browser's windows. They are never saved or sent.
- Settings and cached lyrics are in `%LOCALAPPDATA%\Musiki-Lyrics`.

## Contributing

The code is plain C# 5 and WPF, because that is what the built-in compiler supports: no `$""` strings and no `?.`.

| Folder in `src` | What is in it |
| --- | --- |
| `App` | The lyrics window and frame loop, the tray icon, the small window, detection of covering windows, the quit question |
| `Settings` | The settings screen, the eyedropper, interface translations and fonts |
| `Effects` | Word effects and the dictionary of words that trigger them |
| `Style` | Lyric motions, outlines, springs, color words, wallpaper colors |
| `Lyrics` | Finding, matching and timing lyrics |
| `Music` | The playing song, its position and beat detection |
| `Character` | Musiki, the little character |

**Adding a word to an effect:** the rows at the top of `src/Effects/Effects.cs` look like `"en/fire/fire flames? burn"`: language, effect,
words. `~` adds Turkish suffixes, and a word starting with `!` counts only if the song is in that language.

**Adding interface text:** the key is the Turkish text itself. Add it to the first row of `src/Settings/Lang.cs` and its translation to the
same place in every other row.

## Credits

Lyrics come from [lrc.red](https://lrc.red), [LRCLIB](https://lrclib.net) and [Lastwave Lyrics](https://clashgram.org). Several ideas, and the beat detection, come from [digit](https://github.com/altugcetin/digit). See [THIRD-PARTY.md](THIRD-PARTY.md).

## Check this out too

**[digit](https://github.com/altugcetin/digit)**, made by a friend: a calm, fast desktop for Linux with a notch, a dock, a menu bar, Spotlight, a lock screen and its own apps. It is written in Rust and runs on Hyprland and niri. If you use Linux, give it a try: [digit.rocks](https://digit.rocks).

## License

[MIT](LICENSE). The fonts in `fonts` keep their own licenses, which are in the same folder, and lyrics belong to their owners.
