<img src="brand/logo.svg" alt="Tracewarden" height="48">

**Know what starts before you do.**

Tracewarden lists the programs that Windows starts on its own, checks the file behind each one, and explains why an entry deserves a closer look. It is a read-only tool for defenders. It works without administrator rights and lists every place it could not read.

![Report for a synthetic machine](docs/report-desktop.png)

All data in this repository, including the screenshots, comes from a synthetic machine.

## What it reads

| Area | Source |
|---|---|
| Run keys | `Run`, `RunOnce`, `RunOnceEx` and the policy `Run` key, 64-bit and 32-bit, for the machine and each loaded user |
| Startup folders | The common folder and each user's folder, including redirected folders |
| Services and drivers | The service registry keys, `ServiceDll` libraries and failure commands |
| Scheduled tasks | The Task Scheduler interface, including hidden tasks and COM handlers |
| Winlogon | `Shell`, `Userinit`, `Taskman`, `AppSetup`, `VmApplet`, `GinaDLL`, notification packages and the policy shell |
| Image hijacks | `Debugger`, Application Verifier libraries and silent exit monitors |
| WMI events | Consumers in `root\subscription` and `root\default`, joined with their filters |

For each entry it finds the real target. It looks behind `rundll32`, `regsvr32`, `cmd`, `powershell`, `wscript`, `mshta`, `svchost` and similar hosts, and it decodes encoded PowerShell commands. It then records the SHA-256 hash and the Authenticode status, including Windows catalog signatures.

## Build

You need Windows 10 or 11 (x64), the .NET 8 SDK, and Node.js with npm (tested with Node.js 26). The report page is built first because the program embeds it.

```powershell
cd ui
npm ci
npm run build
cd ..
dotnet build -c Release
```

The program is then at `src\Tracewarden.Cli\bin\Release\net8.0-windows\tracewarden.exe`.

## Use

```powershell
tracewarden scan
tracewarden scan --only RunKey,ScheduledTask --fail-on High
tracewarden diff before.json after.json
tracewarden report snapshot.json
tracewarden rules
```

`scan` saves a JSON snapshot and an HTML report in `tracewarden-output`. Use `--output` to choose another folder. The report is one file that works offline and loads nothing from the network. Its content policy blocks all requests and any script other than its own.

Exit codes: `0` done, `2` wrong usage, `3` failed, `10` an enabled entry reached the `--fail-on` level.

Snapshots contain computer, user and program names. Treat them as private.

### Compare two snapshots

This is the output for the two sample files:

```text
> tracewarden diff samples\baseline.json samples\incident.json
Added 6, removed 1, changed 3, uncertain 0, unchanged 9
  + RunKey Windows Host
  + StartupFolder Invoice.lnk
  + Winlogon Shell [2]
  + WmiSubscription Disk Watch
  + ImageHijack sethc.exe
  + ScheduledTask Telemetry Refresh
  - RunKey OldSync
  ~ StartupFolder Notes.lnk: SHA-256, Signature
  ~ Service FernhillBackup: SHA-256
  ~ ScheduledTask Update: SHA-256, Signature
```

An entry is "uncertain" when it is missing from one snapshot, but that snapshot could not read the whole area. Tracewarden does not call such an entry added or removed.

![Comparison of the two samples](docs/comparison-desktop.png)

## Scores

Each rule that matches adds points and states its reason. The score is the sum, up to 100. `tracewarden rules` prints every rule with its points.

| Score | Level |
|---|---|
| 0 | Clear |
| 1 to 19 | Notice |
| 20 to 44 | Review |
| 45 to 69 | High |
| 70 to 100 | Critical |

![Explanation of one score](docs/entry-details.png)

A score orders the list. It does not prove that a program is malicious, and "Clear" does not prove that it is safe.

## What it never does

- It does not change the registry, services, tasks or WMI. A test inspects the compiled code for calls that would.
- It writes only new files, only in its output folder. It refuses output folders inside Windows, Program Files or a startup folder.
- It does not open network paths, because that could send your credentials to another host. This includes mapped drives and links that lead to a network path.
- It does not open files that exist only in cloud storage, because that would download them.
- It does not go online to check certificates.

## Test

```powershell
dotnet test -c Release
cd ui
npm run lint
npm test
npm run e2e
```

There are 203 .NET tests and 36 report tests. `npm run e2e` creates reports with the Release build and drives them in Microsoft Edge at desktop and phone width.

Results were also compared with the built-in tools on one Windows 11 machine, without administrator rights:

- Every service from `Win32_Service`, every driver from `Win32_SystemDriver` and every task from `Get-ScheduledTask` was present. Service accounts, driver paths and task states matched.
- For 150 randomly chosen target files, the hash and signature status matched `Get-FileHash` and `Get-AuthenticodeSignature`.
- A full scan of about 1,000 entries took 2.3 to 3.3 seconds on a 24-core machine that was running other work.

`dotnet run --project tools/Tracewarden.Samples -- samples` recreates the sample files.

## Limits

- Without administrator rights, the settings of other accounts and some system keys are not readable. Task Scheduler hides some tasks from normal users without saying which ones. The report lists these gaps.
- WMI gives no sign when it leaves out objects, so a WMI result without administrator rights may be incomplete.
- Settings of users who are not signed in are not read, even with administrator rights. Tracewarden does not load their registry files, because loading would change the registry.
- Certificate revocation is not checked online. A revoked certificate can appear as trusted.
- A certificate that someone added to the trusted roots of the machine is trusted here too.
- The location rules judge the path, not the actual file permissions.
- Some scheduled tasks use COM classes that name no file. They are listed as not identified.
- Other autostart methods, such as Explorer extensions, browser extensions, `AppInit_DLLs`, LSA packages and Office add-ins, are not covered.
- A rootkit that hides registry keys or files from Windows also hides them from Tracewarden.
- The scan with administrator rights uses the same code, but it was not run during development.
