# PeytonVault (`bytie-backups`)

A Pip-Boy inspired personal backup vault built for **Windows** and **macOS** to keep your **Portable Travel Drive** safely backed up onto your **4 TB Backup Drive**—complete with XxHash64 verification, dated `_Archive` snapshots, inline file previews, weekly streaks, and Bytey the Vault Pup.

Both your Windows desktop and your MacBook share the same backup log (`_PeytonVault/backup_history.json`) and `_Archive/<yyyy-MM-dd>/` snapshots right on the 4 TB backup drive, so you can plug into whichever computer you’re using and pick up right where you left off.

---

## Features at a Glance

- **Hardware-Locked Drive Binding:** Locks onto your exact travel drive and backup drive (by volume serial on Windows and volume name/UUID on macOS) so stray clicks or changed drive letters never overwrite the wrong drive.
- **Verified One-Way Sync:** Every copied file is hash-verified with **XxHash64** before finalizing.
- **Time-Machine Style `_Archive` & Split Restore:** Overwritten or deleted files are archived by date into `_Archive/<yyyy-MM-dd>/`. In **Files & Archives**, preview images/text/OS-supported documents right in the app, click **View File** to open any snapshot, click **Restore Copy** (`_archive_<date>` appended), or—when restoring a missing file—use **Restore Original** to put it back with its original filename.
- **Background Guard + Plug-In Auto-Open:** Runs quietly in the Windows System Tray or macOS Menu Bar and opens automatically when a bound drive is plugged in (toggleable in **Drive Setup**).
- **ADHD-Friendly Motivation:** Weekly streaks, Grace Shields, milestone perks/badges, historical protected-data chart, 5 dark Fallout/Pip-Boy color schemes, and a celebratory Bytey animation on backup completion.

---

## First-Time Drive Setup (Windows & macOS)

> **Important:** A brand-new install starts in **Mock Test Folders** mode until you lock in your real drives. Once you save your real drives in **Drive Setup**, it switches automatically to Hardware Binding mode.

1. Plug in **both** your **Portable Travel Drive (Source)** and your **4 TB Backup Drive (Destination)** (`PeytonVault` / Windows serial `0135-D589`).
   - *Cable/hub tip:* Both drives need to be connected at the same time—keep a USB-C adapter or hub handy if your MacBook only has USB-C ports and a drive uses USB-A.
2. Open **PeytonVault** and click the **`Drive Setup`** tab at the bottom (or **`DRIVE SETUP...`** under `[ C.A.M.P. DRIVES ]`).
3. Click **`Refresh Drives`** to scan attached external volumes.
4. Under **Detected Volumes**, find your **Portable Travel Drive** and click **`Select Source`**, then click **`Save & Lock Source Drive`** on the right.
5. Find your **4 TB Backup Drive** (`PeytonVault` / `0135-D589`), click **`Select Dest`**, then click **`Save & Lock Destination Drive`** on the right.
   - *Mac tips:* Bind **both** Source and Destination before your first backup (if Source is left blank in hardware mode on macOS, it falls back to `~/Documents`), and make sure your two external drives have distinct volume names (avoid leaving either named `Untitled` or `NO NAME`).

### How to Change Drives Later (Safety Interlock)
Once saved, each drive slot displays **`LOCKED`** and disables selection so you can't accidentally swap drives. If you ever get a replacement drive:

1. In **`Drive Setup`**, click **`Replace Source Drive...`** (or **`Replace Destination Drive...`**).
2. Check **Step 1** (*I replaced my drive or intentionally want to switch it*).
3. Type **`CHANGE`** in **Step 2**, then click **`Unlock Source Selection`** (or **`Unlock Destination Selection`**).
4. Select the new drive from the list and click **`Save & Lock`**.

---

## Setup on Windows

1. Open **`Install PeytonVault\Windows\`** on the backup drive (or extract **`PeytonVault-win-x64-Setup.zip`**) and double-click **`Install PeytonVault.cmd`** (installs into `%LocalAppData%\Programs\PeytonVault\`, creates Desktop and Start Menu shortcuts, and launches the app).
   - *Note:* Keeping the **`Install PeytonVault`** folder at the root of the backup drive is completely safe—PeytonVault automatically preserves it (along with `_Archive` and `_PeytonVault`) during backups.
   - *SmartScreen / Antivirus note:* If Windows SmartScreen says *"Windows protected your PC"*, click **More info → Run anyway** (one-time). If Malwarebytes or Windows Security prompts on first launch, allow or exclude `%LocalAppData%\Programs\PeytonVault\`.
2. Complete **First-Time Drive Setup** above (`Select Source` / `Select Dest` → `Save & Lock`).
3. **After installing to its final location**, go to the **Status** screen under **`[ COMMANDS ]`** and click **`Start at Login: Off`** so it flips to **`Start at Login: On`**.
   - This runs PeytonVault silently in your System Tray on login so it can wake up automatically when you plug a drive in.
   - If you ever want it to stay minimized when drives are plugged in, uncheck **`Auto-open PeytonVault when a bound drive is plugged in`** inside **`Drive Setup`**.

---

## Setup on macOS

1. Open **`Install PeytonVault/Mac/`** on the backup drive, open **`PeytonVault-osx-arm64.dmg`** (for Apple Silicon M1–M4 MacBooks) or **`PeytonVault-osx-x64.dmg`** (for Intel Macs), and drag **`PeytonVault.app`** onto the **`Applications`** folder shortcut—or run the `.pkg` installer wizard.
2. **First launch (One-Time Gatekeeper Approval & Permissions):** Because this is an ad-hoc signed personal app (not paid Apple Developer notarized), macOS may prompt once on first run:
   - **macOS Sonoma / older:** Control-click (right-click) **`PeytonVault.app`** in `/Applications` → choose **Open** → click **Open**.
   - **macOS Sequoia (15+):** Double-click **`PeytonVault.app`** (dismiss the warning), then open **System Settings → Privacy & Security**, scroll to **Security**, and click **Open Anyway** (enter your Mac password once).
   - *Fast in-person Terminal shortcut:* `xattr -dr com.apple.quarantine /Applications/PeytonVault.app`
   - When macOS asks to allow access to **Removable Volumes**, click **Allow**.
3. Complete **First-Time Drive Setup** above (lock in **both** Source and Destination before running your first backup).
4. **After installing into `/Applications/`**, go to the **Status** screen under **`[ COMMANDS ]`** and click **`Start at Login: Off`** → **`Start at Login: On`** so PeytonVault stays in your macOS Menu Bar at login and opens automatically when a bound drive mounts under `/Volumes/`.

---

## Installing Updates (For Peyton)

1. Download the newest release zip from **[GitHub Releases](https://github.com/EmAySee/bytie-backups/releases)**.
2. Quit PeytonVault from the System Tray / Menu Bar (**Exit**), then replace the `PeytonVault` folder (Windows) or `/Applications/PeytonVault.app` (macOS).
3. Relaunch—your settings, drive serial locks, theme, and streaks are stored separately and preserved automatically:
   - **Windows config:** `%AppData%\PeytonVault\vault_config.json`
   - **macOS config:** `~/Library/Application Support/PeytonVault/vault_config.json`
   - **Shared backup log:** `<BackupDrive>/_PeytonVault/backup_history.json`

---

## Building, Packaging & Testing (Developer Reference)

### Windows (`.NET 10`)
```powershell
dotnet build PeytonVault.slnx -c Release
dotnet test PeytonVault.slnx -c Release
.\scripts\package-windows.ps1
# Outputs artifacts/PeytonVault-win-x64-Setup.zip (with clickable Install PeytonVault.cmd)
```

### macOS Packaging (`scripts/package-macos.sh`)
Clone and build on macOS (or inside the macOS QEMU VM). Produces `.app`, drag-and-drop `.dmg`, and `.pkg` installers:
```bash
git clone https://github.com/EmAySee/bytie-backups.git ~/bytie-backups
cd ~/bytie-backups
chmod +x scripts/package-macos.sh

# Apple Silicon MacBook (M1/M2/M3/M4):
./scripts/package-macos.sh osx-arm64

# Intel Mac / macOS Sonoma x86_64 VM:
./scripts/package-macos.sh osx-x64
open artifacts/PeytonVault-osx-x64.dmg
```

**macOS VM Quick Reference (Phantom `10.0.0.76`):**
- Boot VM on Phantom: `cd ~/macos-vm/OSX-KVM && ./OpenCore-Boot.sh` *(leave the `(qemu)` prompt open)*
- VNC display: `10.0.0.76:5900`
- SSH into macOS guest: `ssh -p 2222 mac@10.0.0.76` *(enable System Settings → General → Sharing → Remote Login inside macOS)*
- Pull & build inside VM:
  ```bash
  cd ~/bytie-backups && git pull
  ./scripts/package-macos.sh osx-arm64
  ./scripts/package-macos.sh osx-x64
  ```
- Copy built Mac installers from VM onto the backup drive (`H:\Install PeytonVault\Mac\`) from Banshee PowerShell:
  ```powershell
  scp -P 2222 "mac@10.0.0.76:~/bytie-backups/artifacts/*.dmg" "H:\Install PeytonVault\Mac\"
  scp -P 2222 "mac@10.0.0.76:~/bytie-backups/artifacts/*.pkg" "H:\Install PeytonVault\Mac\"
  ```

### Gift Drive Prep Checklist (`PeytonVault` 4 TB `exFAT`, Serial `0135-D589`)
- Verify hidden drive icons exist at root: `.VolumeIcon.ico`, `.VolumeIcon.icns`, and `Autorun.inf`.
- Run `.\scripts\package-windows.ps1` and copy `artifacts\Install PeytonVault\` to the root of the drive (`<Drive>:\Install PeytonVault\`).
- Drop the Mac `.dmg` / `.pkg` installer(s) into `<Drive>:\Install PeytonVault\Mac\` (Apple Silicon Macs require ad-hoc `codesign` run on macOS).
- If keeping a repo clone inside `<Drive>:\Install PeytonVault\bytie-backups\`, note that `exFAT` triggers Git's one-time ownership prompt (`git config --global --add safe.directory '<Drive>:/Install PeytonVault/bytie-backups'`); run `git pull` to keep it synced.
- Remove any unwanted extra files at the drive root (outside `Install PeytonVault`, `_Archive`, and `_PeytonVault`) so they aren't archived on the first backup, then **safely eject** the drive before unplugging.

### Custom Splash Portrait (`peyton_splash.png`)
To display a dithered portrait of Peyton on the animated Pip-Boy boot splash screen (no rebuild required if dropped beside the binary!), place `peyton_splash.png` in:
- `src/PeytonVault/Assets/peyton_splash.png` and `src/PeytonVault.Mac/Assets/peyton_splash.png` before building, **or**
- Next to `PeytonVault.exe` (Windows) / inside `PeytonVault.app/Contents/Resources/peyton_splash.png` (macOS).
