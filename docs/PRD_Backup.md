# DiskGuardian Backup — 제품 요구사항 정의서 (PRD)

> 버전: 1.0  
> 작성일: 2026-06-20  
> 목표: Acronis True Image + Macrium Reflect 수준의 Windows 백업/복구/마이그레이션 솔루션

---

## 제품 개요

### 한 줄 정의
Windows PC의 전체 디스크·파티션·파일을 이미지로 백업하고, 장애 발생 시 완전 복원하는 전문 백업 솔루션.

### 대상 사용자
| 세그먼트 | 핵심 니즈 |
|---|---|
| 개인 사용자 | SSD 교체 전 OS 마이그레이션, 랜섬웨어 대비 백업 |
| 중소기업 | 정기 자동 백업, 빠른 복구 |
| 컴퓨터 매장 | HDD → SSD 교체 시 OS 이전 |
| IT 관리자 | 서버 이미지 관리, 감사 리포트 |

### 포지셔닝
- DiskGuardian Pro (디스크 관리/소거) 와 **별도 독립 제품**
- 공유: 감사 로그 구조, 인증서 모델, 다크 테마, 한/영 로컬라이제이션 패턴
- 기술 스택: WPF → **WinUI 3** + .NET 9, VSS, WinPE

---

## 기술 스택

| 항목 | 선택 | 이유 |
|---|---|---|
| UI | WinUI 3 | 최신 Windows 11 디자인 언어, Fluent UI |
| 런타임 | .NET 9 (Windows) | DiskGuardian Pro와 동일 |
| 백업 엔진 | VSS (Volume Shadow Copy Service) | 운영 중 시스템 무중단 스냅샷 |
| 이미지 형식 | 자체 `.dgb` (zstd 압축 + AES-256 암호화) | 압축률·속도 균형 |
| 파일 변경 추적 | USN Journal (NTFS Change Journal) | 증분/차등 백업 효율화 |
| 복구 미디어 | WinPE + DISM | DiskGuardian Pro WinPE 빌더 코드 재활용 |
| NAS 연결 | SMB (Windows NetworkCredential) | 사용자 자격증명 안전 저장 |
| 예약 | Windows Task Scheduler COM API | 시스템 서비스 수준 신뢰성 |
| 로그/인증서 | JSONL + SHA-256 (Pro와 동일 구조) | 감사 호환 |

---

## 개발 단계

---

## Phase 1 — 기반 엔진 구축
**기간 목표: 4주**  
**목표: VSS 스냅샷 + 이미지 쓰기 파이프라인 완성**

### 1-1. 프로젝트 셋업

**작업 항목**
- WinUI 3 프로젝트 생성 (`DiskGuardian.Backup`)
- 솔루션 구조 설계
```
DiskGuardian.Backup/
├── Models/
├── ViewModels/
├── Views/
├── Services/
│   ├── VssService.cs          VSS 스냅샷 생성/해제
│   ├── ImageWriterService.cs  .dgb 이미지 스트림 쓰기
│   ├── CompressionService.cs  zstd 압축
│   ├── EncryptionService.cs   AES-256-CBC
│   ├── DiskService.cs         WMI 디스크 열거 (Pro에서 이식)
│   └── AuditLogService.cs     JSONL 감사 로그 (Pro에서 이식)
├── Core/
│   └── BackupEngine.cs        백업 파이프라인 오케스트레이터
└── App.xaml.cs
```
- NuGet 패키지 추가: `AlphaVSS` (VSS .NET 래퍼), `ZstdNet`, `System.Security.Cryptography`

**완료 조건**
- 솔루션 빌드 성공
- WinUI 3 기본 창 실행 확인

---

### 1-2. VSS 스냅샷 엔진 (`VssService.cs`)

**목적**: 운영 중인 시스템 볼륨을 무중단으로 스냅샷

**구현 사항**
```csharp
public class VssService
{
    // 스냅샷 생성 — 볼륨 드라이브 레터 입력, 스냅샷 경로 반환
    Task<string> CreateSnapshotAsync(string volumeLetter, CancellationToken ct);

    // 스냅샷 해제
    Task DeleteSnapshotAsync(string snapshotId);

    // 스냅샷 목록 조회
    List<VssSnapshotInfo> ListSnapshots();
}
```

**핵심 로직**
- `IVssBackupComponents` COM 인터페이스를 통해 스냅샷 생성
- Writer 동기화: SQL Server, Exchange 등 VSS Writer 상태 확인
- 스냅샷 경로(`\\?\GLOBALROOT\Device\HarddiskVolumeShadowCopyN`) 반환
- 실패 시 자동 정리 (스냅샷 릭 방지)

**완료 조건**
- C: 드라이브 스냅샷 생성 및 경로 반환 성공
- 스냅샷 경로에서 파일 읽기 가능 확인
- 프로세스 종료 시 스냅샷 자동 해제 확인

---

### 1-3. 이미지 쓰기 엔진 (`ImageWriterService.cs`)

**목적**: 스냅샷 볼륨을 `.dgb` 이미지 파일로 저장

**`.dgb` 파일 포맷**
```
[Header 512B]
  - Magic: "DGB1"
  - Version: uint16
  - CompressionType: uint8 (0=none, 1=zstd)
  - EncryptionType: uint8 (0=none, 1=aes256)
  - SourceVolume: string
  - SourceSizeBytes: int64
  - BlockSize: int32 (기본 1MB)
  - BlockCount: int64
  - CreatedAtUtc: int64 (Unix timestamp)
  - Checksum: SHA-256 (header)

[Block Table]
  - BlockIndex: int64
  - Offset: int64
  - CompressedSize: int32
  - IsEmpty: bool  (빈 블록 스킵)

[Data Blocks]
  - 압축 + 암호화된 블록 스트림
```

**구현 사항**
```csharp
public class ImageWriterService
{
    Task WriteImageAsync(
        string sourcePath,       // VSS 스냅샷 경로
        string destImagePath,    // .dgb 출력 경로
        BackupOptions options,   // 압축/암호화 설정
        IProgress<BackupProgress> progress,
        CancellationToken ct);
}
```

**핵심 로직**
- 1 MB 블록 단위 읽기
- 제로 블록 감지 → 스킵 (희소 파티션 효율화)
- zstd 압축 → AES-256 암호화 파이프라인
- SHA-256 블록 체크섬 기록
- 병렬 처리: 읽기/압축/쓰기 파이프라인 분리

**완료 조건**
- 10 GB 볼륨 이미지 생성 성공
- 생성된 이미지 SHA-256 검증 통과
- 취소 시 불완전 파일 자동 삭제 확인

---

### 1-4. 기반 UI 셸

**목적**: 내비게이션 구조 및 공통 레이아웃

**화면 목록 (Phase 1 셸만)**
- `MainWindow` — 사이드바 내비게이션 (WinUI 3 NavigationView)
- `DashboardView` — 최근 백업 요약 (빈 상태)
- `BackupCenterView` — 백업 시작 진입점 (빈 상태)

**완료 조건**
- 내비게이션 전환 동작 확인
- 다크 테마 적용 확인

---

## Phase 2 — Backup Center
**기간 목표: 5주**  
**목표: Full / Incremental / Differential / File 백업 완성**

### 2-1. Full Backup — 전체 디스크 백업

**UI 흐름**
```
디스크 선택 → 백업 대상 확인 → 저장 위치 선택 → 옵션 설정 → 실행 → 완료
```

**구현 사항**
- 디스크/파티션 선택 화면 (WMI 열거)
- 저장 위치: 로컬 드라이브 / 외장 드라이브 / NAS
- 옵션: 압축 레벨(없음/빠름/최대), 암호화(없음/AES-256), 분할 크기
- 진행률: 처리 속도(MB/s), 남은 시간(ETA), 완료 블록 수
- 완료 후 감사 로그 기록 + 백업 인증서 생성

**완료 조건**
- C: 드라이브 전체 백업 이미지 생성 성공
- 백업 중 시스템 정상 사용 가능 (VSS 무중단 확인)
- 취소 후 재시작 가능 확인

---

### 2-2. Full Backup — 파티션 백업 / 시스템 백업

**파티션 백업**: 단일 볼륨(D:, E: 등) 선택 백업  
**시스템 백업**: 시스템 파티션 + EFI + WinRE 자동 포함

**추가 구현**
- 시스템 백업 시 EFI 파티션 자동 감지 포함
- 부팅에 필요한 파티션 누락 경고

**완료 조건**
- 시스템 백업으로 생성한 이미지로 다른 PC 복원 가능 확인 (Phase 4에서 검증)

---

### 2-3. File Backup — 폴더/파일 선택 백업

**목적**: 이미지 단위가 아닌 파일/폴더 단위 백업

**구현 사항**
- 폴더 선택 트리뷰
- 포함/제외 필터 (확장자, 크기, 날짜)
- 백업 형식: ZIP 아카이브 or `.dgb` 파일 컨테이너
- 메타데이터 보존: 수정일, 권한

**완료 조건**
- 선택 폴더 백업 및 복원 파일 일치 확인

---

### 2-4. Incremental Backup — 증분 백업

**목적**: 마지막 Full/Incremental 이후 변경된 블록만 백업

**핵심 기술: USN Journal**
```csharp
// NTFS 변경 저널에서 수정된 파일 목록 추출
public class UsnJournalService
{
    Task<List<ChangedFile>> GetChangedFilesSinceAsync(
        string volumeLetter,
        ulong lastUsn,          // 이전 백업 시점 USN
        CancellationToken ct);
}
```

**`.dgb` 증분 헤더 추가 필드**
```
- BackupType: uint8 (0=Full, 1=Incremental, 2=Differential)
- ParentImageId: Guid  (연결된 Full 백업 ID)
- BaseUsn: uint64      (이 백업의 USN 기준점)
```

**완료 조건**
- Full 백업 후 파일 수정 → Incremental 백업 크기가 Full의 10% 미만 확인
- Incremental 체인 복원 성공 확인

---

### 2-5. Differential Backup — 차등 백업

**목적**: 마지막 Full 이후 변경된 모든 블록 백업 (Incremental과 달리 Full 기준 고정)

**차이점**
| 항목 | Incremental | Differential |
|---|---|---|
| 기준 | 직전 백업 | 최초 Full |
| 복원 속도 | 느림 (체인 전체) | 빠름 (Full + 1개) |
| 백업 크기 | 작음 | 중간 |

**완료 조건**
- Full → Differential 복원 성공 확인

---

## Phase 3 — Recovery Center
**기간 목표: 4주**  
**목표: Full / Partition / Bare Metal 복원 완성**

### 3-1. 이미지 리더 엔진 (`ImageReaderService.cs`)

**목적**: `.dgb` 파일 복호화 + 압축 해제 + 볼륨 쓰기

```csharp
public class ImageReaderService
{
    // 이미지 헤더/메타데이터 조회
    Task<BackupImageInfo> ReadHeaderAsync(string imagePath);

    // 볼륨 복원
    Task RestoreVolumeAsync(
        string imagePath,
        string targetVolume,
        IProgress<RestoreProgress> progress,
        CancellationToken ct);

    // 이미지 무결성 검증
    Task<VerificationResult> VerifyImageAsync(string imagePath, CancellationToken ct);
}
```

**완료 조건**
- 백업 이미지 → 동일 볼륨 복원 후 파일 일치 확인
- SHA-256 체크섬 불일치 감지 확인

---

### 3-2. Full Restore — 전체 복원

**UI 흐름**
```
이미지 파일 선택 → 이미지 정보 확인 → 대상 디스크 선택 → 크기 경고 → 실행 → 완료
```

**안전장치**
- 대상이 현재 시스템 디스크일 경우 차단 (WinPE에서만 가능)
- 대상 용량이 이미지보다 작을 경우 차단
- 복원 전 대상 디스크 데이터 삭제 경고

**완료 조건**
- 외장 드라이브 Full 복원 성공
- 복원 후 파일 트리 일치 확인

---

### 3-3. Partition Restore — 파티션 복원

**구현 사항**
- 이미지 내 파티션 목록 표시
- 단일 파티션 선택 복원
- 파티션 크기 불일치 시 비례 축소/확장 옵션

**완료 조건**
- D: 파티션 이미지 → E: 복원 성공

---

### 3-4. Bare Metal Recovery — 새 디스크에 OS 복원

**목적**: 새 SSD/HDD에 운영체제를 포함한 전체 시스템 복원

**구현 방식**
- WinPE 복구 미디어에 복원 엔진 탑재 (DiskGuardian Pro WinPE 빌더 연계)
- WinPE 부팅 → 복원 앱 자동 실행 → 이미지 선택 → 복원

**WinPE 환경 구현 추가 사항**
- 네트워크 드라이버 주입 (NAS에서 이미지 로드 지원)
- 터치/마우스 입력 지원 UI

**완료 조건**
- 새 SSD 장착 PC에서 WinPE 부팅 후 복원 완료
- 복원된 시스템 정상 부팅 확인

---

### 3-5. OS Migration — HDD → SSD 마이그레이션

**목적**: 기존 HDD의 OS를 새 SSD로 이전 (컴퓨터 매장 핵심 기능)

**UI 흐름**
```
소스 디스크 선택 → 대상 SSD 선택 → 크기 조정 옵션 → 실행 → 완료 → 재부팅
```

**핵심 구현**
- 파티션 비례 축소 (SSD가 HDD보다 작을 때 자동 계산)
- MBR → GPT 자동 변환 옵션 (UEFI 부팅 대응)
- `bcdboot`로 부팅 레코드 재생성
- 완료 후 재부팅 안내 (원본 HDD 분리 안내 포함)

**완료 조건**
- 500 GB HDD → 256 GB SSD 마이그레이션 성공
- 마이그레이션 후 SSD 단독 부팅 확인

---

## Phase 4 — Image Manager
**기간 목표: 3주**  
**목표: 백업 이미지 라이프사이클 관리**

### 4-1. 이미지 목록 뷰

**표시 항목**
| 항목 | 설명 |
|---|---|
| 이미지 이름 | 자동 생성 (날짜_볼륨_타입) |
| 백업 유형 | Full / Incremental / Differential / File |
| 원본 볼륨 | C:, D: 등 |
| 백업 날짜 | UTC |
| 원본 크기 | 압축 전 |
| 이미지 크기 | 실제 파일 크기 |
| 상태 | 정상 / 손상 / 미검증 |

---

### 4-2. 압축 / 암호화

**압축**
- 레벨 선택: 없음 / 빠름 (zstd-1) / 기본 (zstd-3) / 최대 (zstd-19)
- 예상 크기 미리 표시

**암호화**
- AES-256-CBC + PBKDF2 키 유도
- 암호 분실 시 복원 불가 경고

---

### 4-3. 무결성 검사

```
이미지 선택 → 검사 시작 → 블록별 SHA-256 검증 → 결과 표시
```

- 손상된 블록 인덱스 목록 표시
- 복구 가능 여부 판단 (패리티 데이터 있을 경우)

---

### 4-4. 이미지 마운트

**목적**: 복원 없이 이미지 내 특정 파일만 꺼내기

**구현 방식**
- 가상 드라이브 마운트 (Windows `ImDisk` 또는 `Arsenal Image Mounter` 연동)
- 마운트된 드라이브 탐색기로 열기
- 언마운트 시 정리

**완료 조건**
- 이미지 마운트 후 특정 파일 복사 성공

---

## Phase 5 — Schedule Center
**기간 목표: 3주**  
**목표: 자동 백업 예약 + 보존 정책**

### 5-1. 예약 설정 UI

| 예약 유형 | 설정 항목 |
|---|---|
| 매일 | 실행 시간 |
| 매주 | 요일 + 시간 |
| 매월 | 날짜 + 시간 |
| 이벤트 기반 | 로그인 시 / PC 유휴 시 |

**백업 체인 설정 예시**
```
매주 월요일 02:00 → Full Backup
매일 화-일 02:00 → Incremental Backup
```

---

### 5-2. Windows Task Scheduler 연동

```csharp
public class SchedulerService
{
    Task CreateScheduleAsync(BackupSchedule schedule);
    Task UpdateScheduleAsync(string scheduleId, BackupSchedule schedule);
    Task DeleteScheduleAsync(string scheduleId);
    List<BackupSchedule> ListSchedules();
}
```

- Task Scheduler COM API (`ITaskService`) 직접 사용
- 백그라운드 실행 시 알림 트레이 아이콘 표시

---

### 5-3. 보존 정책

| 정책 | 설명 |
|---|---|
| 최대 보관 개수 | N개 초과 시 오래된 것부터 자동 삭제 |
| 최대 보관 기간 | N일 초과 시 자동 삭제 |
| 최소 여유 공간 | 저장소 여유 공간 N GB 미만이면 삭제 |
| 버전 보관 | Full 백업은 항상 보존, Incremental만 순환 삭제 |

**완료 조건**
- 예약 등록 후 Task Scheduler에서 확인
- 예약 시간에 백업 자동 실행 확인
- 보존 정책 초과 시 자동 삭제 확인

---

## Phase 6 — NAS / SMB Backup
**기간 목표: 2주**  
**목표: 네트워크 저장소 백업 지원**

### 6-1. NAS 연결 관리

**지원 대상**: SMB (\\server\share), 외장 드라이브

**구현 사항**
```csharp
public class NasConnectionService
{
    Task<bool> ConnectAsync(string uncPath, string username, string password);
    Task DisconnectAsync(string uncPath);
    Task<long> GetFreeSpaceAsync(string uncPath);
    List<NasConnection> GetSavedConnections();
}
```

- 자격증명 Windows Credential Manager에 안전 저장
- 연결 실패 시 재시도 로직 (3회, 지수 백오프)

---

### 6-2. NAS 백업 실행

- 저장 위치 선택에서 NAS 경로 지정 가능
- 전송 속도 표시 (MB/s)
- 네트워크 끊김 시 재연결 후 이어서 전송 (Resume)

**완료 조건**
- NAS 경로에 백업 이미지 저장 성공
- 네트워크 일시 끊김 후 자동 재연결 확인

---

## Phase 7 — Rescue Media & Reports
**기간 목표: 2주**  
**목표: 복구 USB + 리포트 완성**

### 7-1. Rescue Media (WinPE 복구 USB)

- DiskGuardian Pro WinPE 빌더 코드 재활용
- 복원 엔진 자동 탑재
- 네트워크 드라이버 자동 주입 (NAS 복원 지원)
- ISO 생성 / USB 직접 쓰기 선택

---

### 7-2. Reports

**백업 성공률 대시보드**
- 기간별 백업 성공/실패 통계
- 평균 백업 시간, 평균 이미지 크기 추이

**복구 로그**
- 복원 작업 전체 이력

**작업 리포트**
- 특정 기간 백업/복원 작업 목록
- PDF / CSV 내보내기

---

## 데이터 저장 경로

| 데이터 | 경로 |
|---|---|
| 백업 이미지 (기본) | 사용자 지정 |
| 백업 카탈로그 | `%ProgramData%\DiskGuardian\Backup\catalog.json` |
| 예약 설정 | `%ProgramData%\DiskGuardian\Backup\schedules.json` |
| NAS 연결 정보 | Windows Credential Manager |
| 감사 로그 | `%ProgramData%\DiskGuardian\Backup\Audit\audit.jsonl` |
| 설정 | `%ProgramData%\DiskGuardian\Backup\Config\settings.json` |

---

## 안전장치

- 시스템 디스크 복원은 WinPE 환경에서만 허용
- 복원 전 대상 디스크 데이터 삭제 이중 확인
- 이미지 블록 SHA-256 무결성 검증
- 암호화 키 분실 경고 (복원 불가 안내)
- 예약 백업 실패 시 트레이 알림

---

## Phase별 출시 계획

| Phase | 기간 | 주요 기능 | 출시 형태 |
|---|---|---|---|
| 1 | 4주 | VSS 엔진, 이미지 포맷, 프로젝트 셋업 | 내부 |
| 2 | 5주 | Full / Incremental / Differential / File Backup | Alpha |
| 3 | 4주 | Full / Partition / Bare Metal Restore, OS Migration | Beta |
| 4 | 3주 | Image Manager (목록/압축/암호화/검증/마운트) | Beta |
| 5 | 3주 | Schedule Center + 보존 정책 | RC |
| 6 | 2주 | NAS / SMB Backup | RC |
| 7 | 2주 | Rescue Media + Reports | v1.0 |
| **합계** | **23주** | | |
