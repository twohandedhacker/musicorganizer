# Music Organizer

A small Windows 11 app that sorts your music into folders using each file's tags (artist, album, year, genre…).

## Using it
1. Run `MusicOrganizer.exe`. Nothing needs to be installed. Windows SmartScreen may warn about an unsigned app: click **More info → Run anyway**.
2. **Organize** page: click **Browse…** and choose your music folder. Choose a different destination folder if you want one; otherwise the files are organized in place.
3. Click **Preview** to see where every file will go. Then click **Organize**.
4. Changed your mind? Click **Undo last run**.

Open **Settings** to change how files are organized. Every change is saved automatically, and the example at the top of the page shows the result straight away.

| Setting | Options |
|---|---|
| Folder structure | Artist › Album · Artist › Year - Album · Album Artist › Album · Genre › Artist › Album · Year › Artist - Album · Decade › Artist › Album · First letter › Artist › Album · Artist only · Custom |
| File names | Keep original · `01 - Title` · `Artist - Title` · `01 - Artist - Title` · `1-01 Title` · Custom |
| Move or copy | Copy, or move the original files |
| If a file already exists | Skip it · Keep both (adds a number) · Replace it · Keep the larger file |
| Options | Include subfolders · Use Album Artist for folders · Put compilations under "Various Artists" · Disc 1/Disc 2 folders · "Beatles, The" · Two-digit track numbers · Bring album art, .lrc and .cue files along · Delete empty folders after moving |
| Missing tags | The text to use when Artist, Album, Year or Genre is missing |
| File types | mp3, flac, m4a, aac, ogg, opus, wma, wav, aiff, ape, wv |
| Theme | Use Windows setting, Light or Dark |

**Tokens for custom patterns:** `{Artist} {AlbumArtist} {Album} {Title} {Track} {Disc} {Year} {Decade} {Genre} {Composer} {FirstLetter} {Ext}`. Use `\` to start a new folder level.

Settings and the undo log are stored in `%AppData%\MusicOrganizer`.

## Building
Requires the .NET 8 SDK. On Windows, or on Linux/macOS (`EnableWindowsTargeting` is already set in the project file), run:

```
dotnet publish -c Release -o dist
```

The output is `dist\MusicOrganizer.exe`: one self-contained file that doesn't need .NET installed.

Built with WPF, [WPF UI](https://github.com/lepoco/wpfui) for the Fluent look, and [TagLib#](https://github.com/mono/taglib-sharp) for reading tags.

## Download
Get the latest `MusicOrganizer.exe` from the [Releases page](../../releases/latest).
