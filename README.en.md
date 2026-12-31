# DiskGuardian

[한국어](README.md) | **English**

A portable Windows program for **disk health checks, speed tests and erasing**, made for computer shops.

![Health check](docs/images/main.png)

*The health values shown are examples.*

> **Beta.** Erasing has been tested only on simulated disks, **not yet on real disks or in Windows PE.** Erasing cannot be undone, so try it first on a disk you can afford to lose.

> The interface and reports are in Korean only. The [user guide](docs/user-guide.en.md) translates the labels.

## Download

Get the files from [Releases](https://github.com/appboykim/DiskGuardian/releases/latest). There is nothing to install.

| File | Runs on | Can erase |
|---|---|---|
| `DiskGuardian.exe` | Windows 10, 11 | Any disk Windows is not using |
| `DiskGuardian-PE.exe` | Windows PE | Also disks with Windows installed |

The files are not code-signed, so SmartScreen may warn you. Check them against the SHA-256 values in the release notes.

## Features

- Good, caution or bad verdict from SATA SMART values and the NVMe health log
- Sequential and 4K read and write speed
- NVMe Sanitize, ATA Secure Erase (WinPE only) and full overwrite
- Serial number confirmation, a target re-check right before writing, and a sampled check afterwards
- HTML and TXT reports. Values that cannot be read are shown as `N/A`

The program sends nothing over the internet. Reports contain disk serial numbers and any customer details you type in.

## Terms

Free to use; commercial resale is not allowed. The source is public but not under an open-source license. Provided without warranty; you are responsible for any data loss.

Official blog (Korean): https://blog.naver.com/pcpara
