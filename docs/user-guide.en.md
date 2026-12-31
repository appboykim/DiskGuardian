# DiskGuardian user guide

[한국어](사용설명서.md) | **English**

> Erasing cannot be undone. Back up what you need, and try it first on a disk you can afford to lose.

## 1. Health check and speed test

1. Run `DiskGuardian.exe`. It works without administrator rights, but then it cannot read SATA health or erase disks.
2. Pick a disk on the left to see its status.
3. **[속도 측정] (Speed test)** writes a temporary file of up to 1 GB and deletes it. The disk needs a drive letter and at least 768 MB free.
4. **[보고서 저장] (Save report)** saves HTML and TXT files. Set the shop name in **[설정] (Settings)**.

| Label | Meaning |
|---|---|
| 정상 (Good) | Nothing wrong in the values the disk reports |
| 주의 (Caution) | Reallocated or pending sectors, high temperature, little life left, and so on |
| 위험 (Bad) | The disk reached its own failure threshold or reports a fault |
| 확인 불가 (Unknown) | Status could not be read. Always shown for USB-connected disks |

"Good" does not guarantee the disk will not fail.

## 2. Erasing

1. Pick a disk and press **[소거] (Erase)**.
2. Choose a method. Unavailable methods show the reason.
3. Type the last four characters of the serial number, or the capacity number if there is no serial, and press **[소거 시작] (Start)**.
4. A report is saved automatically.

| Method | For | Windows | WinPE |
|---|---|:-:|:-:|
| NVMe Sanitize | NVMe SSDs that support it | Yes | Yes |
| ATA Secure Erase | SATA disks that support it | No | Yes |
| Full overwrite, 1 or 3 passes | Any disk | Yes | Yes |

- [Windows allows ATA Secure Erase only in WinPE](https://learn.microsoft.com/en-us/windows-hardware/drivers/storage/security-group-commands).
- Sanitize and Secure Erase cannot be stopped once started. Keep the power on.
- **Overwriting an SSD can leave data in its spare area.** Prefer Sanitize or Secure Erase.

| Label | Meaning |
|---|---|
| 소거 완료 (Complete) | Finished, and the sampled check found no problem |
| 소거 불완전 (Incomplete) | Some areas could not be written, still held data, or could not be checked |
| 소거 실패, 중단 (Failed, cancelled) | Did not finish. Data may remain |

The check reads samples, not the whole disk.

## 3. Using it in WinPE

Copy `DiskGuardian-PE.exe` to a USB drive and run it from your own WinPE. The WinPE image needs .NET Framework (WinPE-NetFx) and Korean fonts. Reports are saved in `DiskGuardian-보고서` next to the program.

The WinPE version blocks only the WinPE boot media and the disk holding the program. **It can erase disks with Windows installed.**

## 4. Troubleshooting

- **SmartScreen warning:** the files are not code-signed. Compare `Get-FileHash` with the SHA-256 values in the release notes.
- **"다른 프로그램이 쓰고 있습니다" (in use):** close files and Explorer windows on that drive.
- **"BIOS 가 보안 명령을 잠갔습니다" (frozen):** change the BIOS setting or connect the disk to another PC.
- **A temporary password was left on the disk:** Secure Erase failed partway. Keep the report; it contains the password that unlocks the disk.
