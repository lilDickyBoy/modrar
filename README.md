# ModRar

Fast, modern archive manager for **Windows 10 and 11**.

![ModRar](ModRar/Assets/ModRar.png)

- Opens **RAR (incl. RAR5), ZIP, 7Z, TAR, GZ, XZ, BZ2, ZST, ISO, CAB, WIM, ARJ, LZH** and more
- Creates **7Z, ZIP, TAR, TAR.GZ, TAR.XZ, TAR.BZ2**
- AES-256 passwords (optionally hiding the file names), split archives, self-extracting `.exe`, solid archives, compression levels / methods / CPU threads
- Archive browser: search, sort, drag & drop in and out, open files directly, add / delete / rename inside 7Z and ZIP
- Test, benchmark, live progress (speed, time left) with pause, background and cancel
- File Explorer right-click menu (*Compress*, *Extract here*, *Extract to a new folder*, *Extract files…*, *Test*) and file associations
- Liquid-glass look (acrylic on Windows 11), dark and light theme, real Windows title bar buttons
- English, and Turkish when Windows is in Turkish
- Offline installer (`ModRar-Setup.exe`), listed in *Apps* / *Programs and Features*, uninstall removes everything (files, menus, associations, shortcuts, settings)

## Download

Get `ModRar-Setup.exe` from the [Releases](../../releases) page.
If Windows SmartScreen says *"Windows protected your PC"*, click **More info → Run anyway** (the installer is not code-signed).

## Why can't it create RAR archives?

The RAR format belongs to RARLAB. Only WinRAR may create RAR files; everyone else (7-Zip, ModRar…) can only extract them.
ModRar creates 7Z instead, which usually compresses even better.

## Building

GitHub Actions builds everything (`.github/workflows/build.yml`): it downloads the official 7-Zip engine, builds `ModRar` (.NET Framework 4.7.2 / WPF, built into Windows) and packs it into `ModRar-Setup.exe`.
On Windows, run `Publish-to-GitHub.bat` to upload the source and create a release.

## Credits

- Compression engine: [7-Zip](https://www.7-zip.org) by Igor Pavlov — GNU LGPL + unRAR license restriction (see `Engine\License.txt` in the installed folder).
