# Viber Profiles

Run more than one Viber account on the same Windows PC, side by side.

Made by **[imjaadh.me](https://imjaadh.me)**

## What it does

- Lists your Viber profiles, showing which are running and the last four digits of each account number.
- Creates new profiles, each with its own separate Viber data.
- Opens each profile, or brings up the right account's window if it's already running.
- Can add a desktop shortcut for each new profile.

Your normal Viber account appears as **Viber 1**. It stays where it is and isn't copied or moved.

## Install

You need 64-bit Windows 10 or 11 with .NET Framework 4.8 or later (included with Windows 11), and
[Viber for Windows](https://www.viber.com/download/) installed in its usual place:
`%LOCALAPPDATA%\Viber\Viber.exe`.

1. Download `ViberProfiles.exe` from the [latest release](https://github.com/1j4d5/viber-profiles/releases/latest).
2. Put it in a folder where it can stay. Profile shortcuts stop working if you move it.
3. Run it, then select **Create new profile**. Viber opens so you can link it with that account's phone.

The EXE isn't code-signed, so Windows may show a SmartScreen warning. If you'd rather not run a
downloaded EXE, you can build it yourself.

## Good to know

- **Use Viber Profiles or its shortcuts to open your accounts.** If several are running, opening Viber
  from its own shortcut, the Start menu or the taskbar may show the wrong account.
- **Closing a Viber window may leave Viber running** near the clock. Select **Show** in Viber Profiles to bring it back.
- **New profiles are stored in** `%USERPROFILE%\ViberProfiles`. Don't move or delete that folder while you're using them.
- **Files saved from a profile** may go into that profile's own folder.
- **Viber doesn't officially support this.** An update could break it. Quit every Viber profile before updating.
- **There's no delete button**, so account data can't be erased by accident. To remove an added profile:
  save any files you need, unlink this PC in Viber on that account's phone, quit that profile, then
  delete its folder and shortcut. This permanently deletes that profile's data on this PC.

## How it works

Viber finds its data using Windows environment variables. For each launch, Viber Profiles sets
`USERPROFILE`, `APPDATA` and `LOCALAPPDATA` to that profile's folders. This only affects that launch
and doesn't change your Windows settings.

Viber Profiles reads the environment of running Viber processes to match each one to its profile.
To show an account that's in the tray, it sends a click to that process's own tray icon. It never
relaunches a running profile, because that can bring up a different account. The tray click relies
on how Viber works internally. If it fails, the app shows an error instead of opening another account.

Viber Profiles finds an account's last four digits from the name of its data folder. It doesn't open
Viber's message databases and has no networking code of its own. The credit link opens in your browser.

## Build it yourself

Install the [.NET SDK](https://dotnet.microsoft.com/download) (8 or later), then run this in PowerShell:

```powershell
.\build.ps1
```

This creates `dist\ViberProfiles.exe`. If PowerShell blocks the script, run
`dotnet build ViberProfiles.csproj -c Release -o dist` instead.

## Credit and licence

Created by [imjaadh.me](https://imjaadh.me). Released under the
[MIT License with the Commons Clause](LICENSE).

- **You can** use, change and share it for free, as long as you keep the full licence notice and the
  imjaadh.me copyright.
- **You can't sell it.** That includes charging for a product or service, including hosting or support,
  whose value comes entirely or substantially from this software.

The source code is public, but because selling isn't allowed, this isn't an OSI-approved open-source
licence. This summary is only a guide; the [LICENSE](LICENSE) file has the actual terms.

This is an unofficial project. It isn't affiliated with or endorsed by Viber or Rakuten. Viber is a
trademark of its owner.
