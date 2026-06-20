using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using DiskGuardian.Core.Models;

namespace DiskGuardian.Core.Services
{
    public class LocalizationService : INotifyPropertyChanged
    {
        private const string English = "English (US)";
        private const string Korean = "한국어 (Korean)";

        private static readonly DependencyProperty OriginalTextProperty =
            DependencyProperty.RegisterAttached("OriginalText", typeof(string), typeof(LocalizationService));

        private static readonly DependencyProperty OriginalContentProperty =
            DependencyProperty.RegisterAttached("OriginalContent", typeof(string), typeof(LocalizationService));

        private readonly Dictionary<string, Dictionary<string, string>> _resources = new()
        {
            [English] = new Dictionary<string, string>
            {
                ["App.BrandTag"] = "ENTERPRISE PLATFORM",
                ["App.Title"] = "DiskGuardian Pro",
                ["App.HeaderTitle"] = "DiskGuardian Professional Storage Suite",
                ["App.HeaderSubtitle"] = "Enterprise SSD/HDD sanitization & diagnostic management tool",
                ["App.StatusOnline"] = "System Online",
                ["App.PrivilegeAdmin"] = "Privilege: Administrator",

                ["Nav.MonitorGroup"] = "MONITOR & DIAGNOSE",
                ["Nav.Dashboard"] = "Dashboard",
                ["Nav.DiskManager"] = "Disk Manager",
                ["Nav.SmartMonitor"] = "SMART Monitor",
                ["Nav.BenchmarkLab"] = "Benchmark Lab",
                ["Nav.ToolsGroup"] = "TOOLS & OPERATIONS",
                ["Nav.SecureErase"] = "Secure Erase Center",
                ["Nav.NvmeCenter"] = "NVMe Center",
                ["Nav.SsdToolbox"] = "SSD Toolbox",
                ["Nav.PartitionManager"] = "Partition Manager",
                ["Nav.CloneCenter"] = "Clone Center",
                ["Nav.WinpeBuilder"] = "WinPE Builder",
                ["Nav.SystemGroup"] = "SYSTEM & REPORTS",
                ["Nav.Reports"] = "Reports & Certs",
                ["Nav.Logs"] = "Logs & Audit",
                ["Nav.Settings"] = "Settings",

                ["Settings.Title"] = "Global Settings",
                ["Settings.Subtitle"] = "Adjust global configuration profiles, security preferences, and check software updates.",
                ["Settings.SecuritySection"] = "SECURITY & SAFETY POLICIES",
                ["Settings.ProtectSystemDisk"] = "Enforce System Boot Drive Write Protection Shield",
                ["Settings.ProtectSystemDiskHelp"] = "Prevents format, partition deletion, and cryptographic sanitize operations on the OS boot volume (typically C:).",
                ["Settings.DoubleConfirm"] = "Require Double-Confirmation Validation before Sanitization",
                ["Settings.DoubleConfirmHelp"] = "Forces a manual warning checkbox validation and confirmation sequence before initializing any disk erase logic.",
                ["Settings.AutoCertificates"] = "Auto-Generate and Local Backup Wipe Certificates",
                ["Settings.AutoCertificatesHelp"] = "Automatically writes a signed sanitization proof (HTML certificate and JSON metadata) to local store on success.",
                ["Settings.PreferencesSection"] = "GLOBAL PREFERENCES & INTERFACE",
                ["Settings.TemperatureUnit"] = "Telemetry Temperature Unit:",
                ["Settings.Celsius"] = "Celsius (°C)",
                ["Settings.Fahrenheit"] = "Fahrenheit (°F)",
                ["Settings.Language"] = "Application Language:",
                ["Settings.LanguageHelp"] = "Set system visual display language",
                ["Settings.RefreshInterval"] = "WMI Storage Refresh Interval:",
                ["Settings.RefreshIntervalHelp"] = "Data poll frequency for drive metrics",
                ["Settings.UpdateChannel"] = "Software Update Channel:",
                ["Settings.UpdateChannelHelp"] = "Toggle stability target levels",
                ["Settings.Save"] = "SAVE GLOBAL PROFILES",
                ["Settings.SystemInfo"] = "SYSTEM INFORMATION",
                ["Settings.SoftwareVersion"] = "SOFTWARE VERSION",
                ["Settings.LicenseSubscription"] = "LICENSE SUBSCRIPTION",
                ["Settings.LicenseExpiration"] = "LICENSE EXPIRATION",
                ["Settings.LicensedOrganization"] = "LICENSED ORGANIZATION",
                ["Settings.CheckUpdates"] = "CHECK FOR SOFTWARE UPDATES",
                ["Settings.LocalInstallation"] = "Local installation",
                ["Settings.NotEnforced"] = "Not enforced",
                ["Settings.SavedTitle"] = "Settings Saved",
                ["Settings.SavedMessage"] = "Global settings saved to:",
                ["Settings.UpdateTitle"] = "Software Update",
                ["Settings.NoManifest"] = "No update manifest is configured.",
                ["Settings.PlaceManifest"] = "Place a deployment manifest at:",
                ["Settings.ManifestChannelMismatch"] = "Configured update manifest channel does not match the selected channel.",
                ["Settings.UpdateAvailable"] = "Update available:",
                ["Settings.ReleaseDate"] = "Release date:",
                ["Settings.Download"] = "Download:",
                ["Settings.NoNewerRelease"] = "No newer release found in configured manifest.",
                ["Settings.Current"] = "Current:",
                ["Settings.Manifest"] = "Manifest:",
                ["Settings.UpdateFailed"] = "Update check failed:"
            },
            [Korean] = new Dictionary<string, string>
            {
                ["App.BrandTag"] = "엔터프라이즈 플랫폼",
                ["App.Title"] = "DiskGuardian Pro",
                ["App.HeaderTitle"] = "DiskGuardian 전문가용 스토리지 관리 도구",
                ["App.HeaderSubtitle"] = "기업용 SSD/HDD 삭제, 진단, 관리 유틸리티",
                ["App.StatusOnline"] = "시스템 온라인",
                ["App.PrivilegeAdmin"] = "권한: 관리자",

                ["Nav.MonitorGroup"] = "모니터링 및 진단",
                ["Nav.Dashboard"] = "대시보드",
                ["Nav.DiskManager"] = "디스크 관리자",
                ["Nav.SmartMonitor"] = "SMART 모니터",
                ["Nav.BenchmarkLab"] = "벤치마크",
                ["Nav.ToolsGroup"] = "도구 및 작업",
                ["Nav.SecureErase"] = "보안 삭제 센터",
                ["Nav.NvmeCenter"] = "NVMe 센터",
                ["Nav.SsdToolbox"] = "SSD 도구",
                ["Nav.PartitionManager"] = "파티션 관리자",
                ["Nav.CloneCenter"] = "복제 센터",
                ["Nav.WinpeBuilder"] = "WinPE 제작",
                ["Nav.SystemGroup"] = "시스템 및 보고서",
                ["Nav.Reports"] = "보고서 및 인증서",
                ["Nav.Logs"] = "로그 및 감사",
                ["Nav.Settings"] = "설정",

                ["Settings.Title"] = "전역 설정",
                ["Settings.Subtitle"] = "전역 구성, 보안 정책, 업데이트 확인 설정을 조정합니다.",
                ["Settings.SecuritySection"] = "보안 및 안전 정책",
                ["Settings.ProtectSystemDisk"] = "시스템 부팅 드라이브 쓰기 보호 적용",
                ["Settings.ProtectSystemDiskHelp"] = "OS 부팅 볼륨(일반적으로 C:)의 포맷, 파티션 삭제, 암호화 삭제 작업을 방지합니다.",
                ["Settings.DoubleConfirm"] = "삭제 전 이중 확인 요구",
                ["Settings.DoubleConfirmHelp"] = "디스크 삭제 작업을 시작하기 전에 수동 확인 체크와 확인 절차를 강제합니다.",
                ["Settings.AutoCertificates"] = "삭제 인증서 자동 생성 및 로컬 백업",
                ["Settings.AutoCertificatesHelp"] = "성공 시 서명된 삭제 증명서(HTML 인증서와 JSON 메타데이터)를 로컬 저장소에 기록합니다.",
                ["Settings.PreferencesSection"] = "전역 환경 설정 및 인터페이스",
                ["Settings.TemperatureUnit"] = "온도 표시 단위:",
                ["Settings.Celsius"] = "섭씨 (°C)",
                ["Settings.Fahrenheit"] = "화씨 (°F)",
                ["Settings.Language"] = "애플리케이션 언어:",
                ["Settings.LanguageHelp"] = "시스템 표시 언어를 설정합니다",
                ["Settings.RefreshInterval"] = "WMI 스토리지 새로고침 간격:",
                ["Settings.RefreshIntervalHelp"] = "드라이브 지표 갱신 주기를 설정합니다",
                ["Settings.UpdateChannel"] = "소프트웨어 업데이트 채널:",
                ["Settings.UpdateChannelHelp"] = "배포 안정성 채널을 선택합니다",
                ["Settings.Save"] = "전역 설정 저장",
                ["Settings.SystemInfo"] = "시스템 정보",
                ["Settings.SoftwareVersion"] = "소프트웨어 버전",
                ["Settings.LicenseSubscription"] = "라이선스 구독",
                ["Settings.LicenseExpiration"] = "라이선스 만료",
                ["Settings.LicensedOrganization"] = "라이선스 사용자",
                ["Settings.CheckUpdates"] = "소프트웨어 업데이트 확인",
                ["Settings.LocalInstallation"] = "로컬 설치",
                ["Settings.NotEnforced"] = "적용 안 함",
                ["Settings.SavedTitle"] = "설정 저장됨",
                ["Settings.SavedMessage"] = "전역 설정 저장 위치:",
                ["Settings.UpdateTitle"] = "소프트웨어 업데이트",
                ["Settings.NoManifest"] = "업데이트 매니페스트가 구성되어 있지 않습니다.",
                ["Settings.PlaceManifest"] = "배포 매니페스트를 다음 위치에 배치하세요:",
                ["Settings.ManifestChannelMismatch"] = "업데이트 매니페스트 채널이 선택한 채널과 다릅니다.",
                ["Settings.UpdateAvailable"] = "사용 가능한 업데이트:",
                ["Settings.ReleaseDate"] = "릴리스 날짜:",
                ["Settings.Download"] = "다운로드:",
                ["Settings.NoNewerRelease"] = "구성된 매니페스트에서 더 새로운 릴리스를 찾지 못했습니다.",
                ["Settings.Current"] = "현재:",
                ["Settings.Manifest"] = "매니페스트:",
                ["Settings.UpdateFailed"] = "업데이트 확인 실패:"
            }
        };

        private readonly Dictionary<string, string> _koLiterals = new(StringComparer.Ordinal)
        {
            ["System Overview"] = "시스템 개요",
            ["Manage connected storage devices, view detailed telemetry, and check health conditions."] = "연결된 저장 장치를 관리하고 상세 정보와 상태를 확인합니다.",
            ["Disk Manager"] = "디스크 관리자",
            ["Select Drive"] = "드라이브 선택",
            ["Disk Partition"] = "디스크 파티션",
            ["Firmware Version"] = "펌웨어 버전",
            ["TRIM Status"] = "TRIM 상태",
            ["Capacity Size"] = "용량",
            ["Device OS Path"] = "장치 OS 경로",
            ["Health Condition"] = "상태",
            ["Device Index"] = "장치 인덱스",
            ["SMART Status Health"] = "SMART 상태",
            ["Critical Warning"] = "치명적 경고",
            ["Composite Temperature"] = "복합 온도",
            ["Available Spare"] = "예비 영역",
            ["Percentage Used"] = "사용률",
            ["Media and Data Integrity Errors"] = "미디어 및 데이터 무결성 오류",
            ["Enabled / Active"] = "활성화됨",
            ["Value: 0"] = "값: 0",
            ["Value: 100%"] = "값: 100%",
            ["Storage Health Score"] = "스토리지 상태 점수",
            ["SMART Status"] = "SMART 상태",
            ["Drive Life"] = "드라이브 수명",
            ["Average Temp"] = "평균 온도",
            ["Capacity Overview"] = "용량 개요",
            ["Running Tasks"] = "실행 중인 작업",
            ["SMART Alerts"] = "SMART 경고",
            ["Reallocated Sector Count Alert"] = "재할당 섹터 수 경고",
            ["Removable Storage"] = "이동식 저장소",
            ["DoD Secure Wipe"] = "DoD 보안 삭제",
            ["Backup recommended."] = "백업을 권장합니다.",

            ["Benchmark Lab"] = "벤치마크",
            ["Run Sequential & Random read/write speed tests to evaluate raw storage throughput and IOPS latency."] = "순차 및 랜덤 읽기/쓰기 속도로 저장 장치 처리량과 IOPS 지연을 평가합니다.",
            ["SELECT TARGET DRIVE"] = "대상 드라이브 선택",
            ["Start Benchmark"] = "벤치마크 시작",
            ["Abort Benchmark"] = "벤치마크 중단",
            ["SEQUENTIAL READ"] = "순차 읽기",
            ["SEQUENTIAL WRITE"] = "순차 쓰기",
            ["RANDOM 4K READ"] = "랜덤 4K 읽기",
            ["RANDOM 4K WRITE"] = "랜덤 4K 쓰기",
            ["TEST DATE"] = "테스트 일시",
            ["TARGET DRIVE"] = "대상 드라이브",
            ["SEQ READ"] = "순차 읽기",
            ["SEQ WRITE"] = "순차 쓰기",
            ["4K RAN READ"] = "4K 랜덤 읽기",
            ["4K RAN WRITE"] = "4K 랜덤 쓰기",

            ["SMART Monitor & Health Diagnostics"] = "SMART 모니터 및 상태 진단",
            ["Analyze telemetry SMART registers, diagnostic attributes, raw storage logs, and physical drive health status."] = "SMART 원격 측정, 진단 속성, 원시 저장 로그, 물리 드라이브 상태를 분석합니다.",
            ["SELECT DRIVE"] = "드라이브 선택",
            ["HEALTH"] = "상태",
            ["Interface:"] = "인터페이스:",
            ["Firmware:"] = "펌웨어:",
            ["DRIVE TEMP"] = "드라이브 온도",
            ["ID"] = "ID",
            ["ATTRIBUTE NAME"] = "속성 이름",
            ["CURRENT"] = "현재",
            ["WORST"] = "최악",
            ["THRESHOLD"] = "임계값",
            ["RAW VALUE (HEX)"] = "원시 값(HEX)",
            ["STATUS"] = "상태",

            ["Secure Erase Center"] = "보안 삭제 센터",
            ["NVMe Center"] = "NVMe 센터",
            ["SSD Toolbox"] = "SSD 도구",
            ["Partition Manager"] = "파티션 관리자",
            ["Clone Center"] = "복제 센터",
            ["WinPE Recovery Builder"] = "WinPE 복구 미디어 제작",
            ["Reports & Certificates"] = "보고서 및 인증서",
            ["Logs & Audit"] = "로그 및 감사",
            ["SELECT SOURCE DRIVE (READ ONLY)"] = "원본 드라이브 선택(읽기 전용)",
            ["SELECT DESTINATION DRIVE (OVERWRITTEN)"] = "대상 드라이브 선택(덮어씀)",
            ["Model Name:"] = "모델명:",
            ["Capacity:"] = "용량:",
            ["Serial Number:"] = "시리얼 번호:",
            ["Firmware Revision:"] = "펌웨어 버전:",
            ["Interface/Bus:"] = "인터페이스/버스:",
            ["Partition Count:"] = "파티션 수:",
            ["CLONING MODE OPTIONS"] = "복제 모드 옵션",
            ["System Migration"] = "시스템 마이그레이션",
            ["1:1 Sector Clone"] = "1:1 섹터 복제",
            ["Proportional Partition Fit"] = "비례 파티션 맞춤",
            ["START CLONING OPERATION"] = "복제 작업 시작",
            ["ABORT OPERATION"] = "작업 중단",

            ["SSD HEALTH PREDICTION"] = "SSD 상태 예측",
            ["Overall Wear Status"] = "전체 마모 상태",
            ["LIFE LEFT"] = "남은 수명",
            ["Host Writes (Lifetime)"] = "호스트 쓰기(전체)",
            ["NAND Writes (Lifetime)"] = "NAND 쓰기(전체)",
            ["Over-Provisioning (OP) Allocation"] = "오버 프로비저닝(OP) 할당",
            ["Target OP Ratio"] = "대상 OP 비율",
            ["Formatted User Capacity"] = "포맷된 사용자 용량",
            ["OP Space Reserved"] = "예약된 OP 공간",
            ["Apply Over-Provisioning Settings"] = "오버 프로비저닝 설정 적용",
            ["Performance Optimization"] = "성능 최적화",
            ["OPTIMIZATION CRITERIA"] = "최적화 기준",
            ["Controller Block Alignment Check"] = "컨트롤러 블록 정렬 확인",
            ["Optimal"] = "최적",
            ["TRIM Sweep In Progress..."] = "TRIM 처리 중...",
            ["Execute Performance Optimize"] = "성능 최적화 실행",

            ["BASE RECOVERY WIM IMAGE SOURCE"] = "기본 복구 WIM 이미지 소스",
            ["Browse"] = "찾아보기",
            ["RECOVERY TARGET SELECTION"] = "복구 대상 선택",
            ["USB Flash Drive"] = "USB 플래시 드라이브",
            ["ISO Image File"] = "ISO 이미지 파일",
            ["Select target USB device:"] = "대상 USB 장치 선택:",
            ["Output ISO Image Path:"] = "출력 ISO 이미지 경로:",
            ["WINPE KERNEL INTEGRATION OPTIONS"] = "WinPE 커널 통합 옵션",
            ["Inject NVMe / Storage Controller Drivers"] = "NVMe/스토리지 컨트롤러 드라이버 삽입",
            ["Auto-Start DiskGuardian Pro Suite on Boot"] = "부팅 시 DiskGuardian Pro 자동 시작",
            ["Enable Network Diagnostics Stack (LAN support)"] = "네트워크 진단 스택 활성화(LAN 지원)",
            ["DANGEROUS DESTRUCTIVE WRITE"] = "위험한 파괴적 쓰기",
            ["Confirm I understand this risk"] = "위험을 이해했음을 확인",
            ["START BUILDING RECOVERY MEDIA"] = "복구 미디어 제작 시작",
            ["BUILD PROCESS TERMINAL LOG"] = "빌드 프로세스 터미널 로그",
            ["CURRENT TASK STATUS"] = "현재 작업 상태",
            ["ABORT WINPE COMPILATION"] = "WinPE 컴파일 중단",

            ["EXPORT HTML CERTIFICATE"] = "HTML 인증서 내보내기",
            ["Export Full History (JSON)"] = "전체 기록 내보내기(JSON)",
            ["EXPORT AUDIT LOGS"] = "감사 로그 내보내기",
            ["CLEAR LOG VIEW"] = "로그 보기 지우기"
            ,
            ["Migrate system partitions, clone storage drives, and build sector-by-sector disk image backups."] = "시스템 파티션을 이전하고 저장 장치를 복제하며 섹터 단위 디스크 이미지 백업을 만듭니다.",
            ["Copies OS boot loader and C: drive only. Optimized for SSD upgrades."] = "OS 부트 로더와 C: 드라이브만 복사합니다. SSD 업그레이드에 최적화되어 있습니다.",
            ["Copies all sectors (used and free). Safe backup for complex recovery."] = "사용 중이거나 비어 있는 모든 섹터를 복사합니다. 복잡한 복구를 위한 안전한 백업 방식입니다.",
            ["Resizes partitions proportionally to fit the destination drive size."] = "대상 드라이브 크기에 맞게 파티션을 비례 조정합니다.",
            ["DATA ERASURE WARNING"] = "데이터 삭제 경고",
            ["I confirm data overwrite"] = "데이터 덮어쓰기를 확인합니다",
            ["START CLONING PROCESS"] = "복제 프로세스 시작",
            ["CLONING PROGRESS STATUS"] = "복제 진행 상태",
            ["TRANSFER SPEED"] = "전송 속도",
            ["ESTIMATED REMAINING"] = "예상 남은 시간",
            ["ABORT CLONING OPERATION"] = "복제 작업 중단",

            ["Security Logs & Audit Trail"] = "보안 로그 및 감사 추적",
            ["Review system hardware events, secure erasure confirmations, and corporate data security audit activity."] = "시스템 하드웨어 이벤트, 보안 삭제 확인, 데이터 보안 감사 활동을 검토합니다.",
            ["SEARCH EVENT LOGS"] = "이벤트 로그 검색",
            ["FILTER BY LEVEL"] = "수준별 필터",
            ["FILTER BY SOURCE MODULE"] = "소스 모듈별 필터",
            ["Export Logs (CSV)"] = "로그 내보내기(CSV)",
            ["Clear Audit"] = "감사 로그 지우기",
            ["LOG ENTRY DETAILED VIEW"] = "로그 항목 상세 보기",
            ["Timestamp:"] = "시간:",
            ["Event ID:"] = "이벤트 ID:",
            ["Source:"] = "소스:",
            ["Operator:"] = "작업자:",

            ["Access NVMe Controller details, Namespace management, and execute hardware Sanitize commands."] = "NVMe 컨트롤러 세부 정보와 네임스페이스를 관리하고 하드웨어 삭제 명령을 실행합니다.",
            ["ACTIVE NVMe CONTROLLER"] = "활성 NVMe 컨트롤러",
            ["Controller Vendor"] = "컨트롤러 제조사",
            ["NVMe Specification"] = "NVMe 사양",
            ["PCIe Interface"] = "PCIe 인터페이스",
            ["Controller Status"] = "컨트롤러 상태",
            ["ONLINE / SAFE"] = "온라인 / 안전",
            ["Namespace & Format Management"] = "네임스페이스 및 포맷 관리",
            ["Optimal block alignment"] = "최적 블록 정렬",
            ["Sector Size"] = "섹터 크기",
            ["LBA Type"] = "LBA 유형",
            ["Total Sectors"] = "전체 섹터",
            ["Note: Format NVM commands erase namespaces logically. For absolute data sanitization at the flash controller level, use Sanitize commands."] = "참고: Format NVM 명령은 네임스페이스를 논리적으로 삭제합니다. 플래시 컨트롤러 수준의 완전한 데이터 삭제에는 Sanitize 명령을 사용하세요.",
            ["NVMe Sanitize Center"] = "NVMe 삭제 센터",
            ["NVMe Sanitize bypasses standard logical volume blocks, initiating a hardware-level flash erase procedure inside the controller."] = "NVMe Sanitize는 표준 논리 볼륨 블록을 우회해 컨트롤러 내부에서 하드웨어 수준 플래시 삭제 절차를 시작합니다.",
            ["SELECT SANITIZE PROTOCOL"] = "삭제 프로토콜 선택",
            ["Cryptographic Erase (Crypto)"] = "암호화 삭제(Crypto)",
            ["Instantly destroys the internal media encryption key. All NAND data immediately becomes unreadable."] = "내부 미디어 암호화 키를 즉시 파기하여 모든 NAND 데이터를 읽을 수 없게 만듭니다.",
            ["Execute"] = "실행",
            ["Block Erase (Physical)"] = "블록 삭제(물리)",
            ["Sends low-level voltage pulses to physically clear all NAND memory blocks. Thorough but takes longer."] = "낮은 수준의 전압 펄스를 보내 모든 NAND 메모리 블록을 물리적으로 삭제합니다. 철저하지만 시간이 더 걸립니다.",
            ["Running NVMe Sanitize..."] = "NVMe 삭제 실행 중...",
            ["Abort Sanitize Command"] = "삭제 명령 중단",

            ["Create, delete, format, and resize partition volumes while protecting operating system system volumes."] = "운영체제 시스템 볼륨을 보호하면서 파티션 볼륨 생성, 삭제, 포맷, 크기 조정을 수행합니다.",
            ["VOLUME VISUAL MAP"] = "볼륨 시각 맵",
            ["Unallocated"] = "미할당",
            ["Reserved Block"] = "예약 블록",
            ["SELECTED VOLUME OPERATIONS"] = "선택한 볼륨 작업",
            ["Volume:"] = "볼륨:",
            ["Label:"] = "레이블:",
            ["FileSystem:"] = "파일 시스템:",
            ["System Volume: Operations Locked"] = "시스템 볼륨: 작업 잠김",
            ["Format Volume"] = "볼륨 포맷",
            ["Delete Volume"] = "볼륨 삭제",
            ["Convert GPT/MBR"] = "GPT/MBR 변환",
            ["VOLUME"] = "볼륨",
            ["LABEL"] = "레이블",
            ["FILE SYSTEM"] = "파일 시스템",
            ["CAPACITY"] = "용량",
            ["SECURITY STATUS"] = "보안 상태",
            ["Standard Logical Partition"] = "표준 논리 파티션",

            ["Generate professional PDF wipe certificates, audit sanitization runs, and export JSON datasets."] = "전문 삭제 인증서를 생성하고 삭제 실행을 감사하며 JSON 데이터셋을 내보냅니다.",
            ["SANITIZATION CERTIFICATE HISTORY"] = "삭제 인증서 기록",
            ["DATA SANITIZATION GUARANTEE"] = "데이터 삭제 보증",
            ["OFFICIAL CERTIFICATE OF PERMANENT DATA DESTRUCTION"] = "영구 데이터 파기 공식 인증서",
            ["DiskGuardian Storage Security Center - Enterprise Audit Compliant"] = "DiskGuardian 스토리지 보안 센터 - 기업 감사 준수",
            ["Certificate Ref ID:"] = "인증서 참조 ID:",
            ["Sanitization Date/Time:"] = "삭제 일시:",
            ["Target Device Model:"] = "대상 장치 모델:",
            ["Device Serial Number:"] = "장치 시리얼 번호:",
            ["Device Total Capacity:"] = "장치 총 용량:",
            ["Sanitization Method:"] = "삭제 방식:",
            ["Verification Status:"] = "검증 상태:",
            ["Authorized Operator:"] = "승인된 작업자:",
            ["DIGITAL AUDIT SIGNATURE KEY"] = "디지털 감사 서명 키",
            ["DiskGuardian Security Seal"] = "DiskGuardian 보안 인장",
            ["SECURELY VERIFIED"] = "안전하게 검증됨",
            ["This certificate guarantees 100% zero/pattern write verification across all address ranges."] = "이 인증서는 전체 주소 범위에 대한 100% 제로/패턴 쓰기 검증을 보증합니다.",

            ["Permanently sanitize storage devices using certified overwrite algorithms. Destroyed data cannot be recovered by forensic tools."] = "인증된 덮어쓰기 알고리즘으로 저장 장치를 영구 삭제합니다. 삭제된 데이터는 포렌식 도구로 복구할 수 없습니다.",
            ["TARGET DEVICE SELECTED"] = "선택된 대상 장치",
            ["Select Sanitization Algorithm"] = "삭제 알고리즘 선택",
            ["Quick Erase (1 Pass)"] = "빠른 삭제(1회)",
            ["Overwrites MBR, partition tables, and directory headers. Fast but data might be recoverable."] = "MBR, 파티션 테이블, 디렉터리 헤더를 덮어씁니다. 빠르지만 데이터가 복구될 수 있습니다.",
            ["Zero Fill / Single Overwrite (1 Pass)"] = "제로 필 / 단일 덮어쓰기(1회)",
            ["Fills all sectors of the target storage drive with 0x00 pattern. Prevents software recovery."] = "대상 저장 드라이브의 모든 섹터를 0x00 패턴으로 채워 소프트웨어 복구를 방지합니다.",
            ["DoD 5220.22-M Sanitization (3 Passes)"] = "DoD 5220.22-M 삭제(3회)",
            ["Standard military data destruction. Pass 1: Zeros, Pass 2: Ones, Pass 3: Random characters, followed by hardware verify. Secure for all magnetic HDD disks."] = "표준 군용 데이터 파기 방식입니다. 1회 0, 2회 1, 3회 랜덤 문자 후 하드웨어 검증을 수행합니다. 자기식 HDD에 적합합니다.",
            ["Danger Zone"] = "위험 영역",
            ["You are about to securely wipe all partition tables, system directories, and user files stored on the selected target disk."] = "선택한 대상 디스크의 모든 파티션 테이블, 시스템 디렉터리, 사용자 파일을 보안 삭제하려고 합니다.",
            ["Type 'ERASE' to confirm target destruction:"] = "대상 파기를 확인하려면 'ERASE'를 입력하세요:",
            ["Wiping Drive..."] = "드라이브 삭제 중...",
            ["Initialize Secure Wipe"] = "보안 삭제 시작",
            ["Cancel Operation"] = "작업 취소",

            ["Monitor SSD Life Expectancy, verify TRIM Status, optimize flash memory blocks, and manage Over-Provisioning limits."] = "SSD 예상 수명을 모니터링하고 TRIM 상태를 확인하며 플래시 메모리 블록과 오버 프로비저닝을 관리합니다.",
            ["ACTIVE / FUNCTIONAL"] = "활성 / 정상",
            ["OP allocates a percentage of free storage space to be reserved exclusively by the controller. This space is used to perform garbage collection, wear leveling, and bad block replacement, significantly extending SSD life."] = "OP는 여유 공간 일부를 컨트롤러 전용 예약 공간으로 할당합니다. 이 공간은 가비지 컬렉션, 웨어 레벨링, 불량 블록 대체에 사용되어 SSD 수명을 연장합니다.",
            ["Optimizing performance executes a force TRIM command sweep across all volume partition layers. This tells the SSD controller to deallocate deleted logical blocks from physical memory cells, restoring raw speed throughput."] = "성능 최적화는 모든 볼륨 파티션 계층에 강제 TRIM 명령을 실행합니다. SSD 컨트롤러가 삭제된 논리 블록을 물리 셀에서 해제하도록 하여 원시 처리 속도를 회복합니다.",
            ["Host-to-NAND Write Amplification Factor"] = "호스트-NAND 쓰기 증폭 계수",

            ["Build bootable Windows PE recovery drives and compile custom ISO storage images containing DiskGuardian suite."] = "부팅 가능한 Windows PE 복구 드라이브를 만들고 DiskGuardian 제품군이 포함된 사용자 지정 ISO 이미지를 컴파일합니다.",
            ["Formatting USB partition tables will destroy all existing files permanently. Backup target storage before proceeding."] = "USB 파티션 테이블을 포맷하면 기존 파일이 모두 영구 삭제됩니다. 진행 전 대상 저장 장치를 백업하세요."
            ,
            ["Crucial MX500 2TB ??Pass 2/3"] = "Crucial MX500 2TB - 2/3 단계",
            ["Seagate Barracuda ??Reallocated 24 sectors. Backup recommended."] = "Seagate Barracuda - 24개 섹터가 재할당되었습니다. 백업을 권장합니다.",
            ["| Serial:"] = "| 시리얼:",
            ["Review system hardware events, secure erasure confirmations, and corporate data security audit trails."] = "시스템 하드웨어 이벤트, 보안 삭제 확인, 기업 데이터 보안 감사 추적을 검토합니다.",
            ["Access NVMe Controller details, Namespace management, and execute hardware Sanitize command protocols."] = "NVMe 컨트롤러 세부 정보와 네임스페이스를 관리하고 하드웨어 삭제 명령 프로토콜을 실행합니다.",
            ["Note: Format NVM commands erase namespaces logically. For absolute data sanitization at the controller NAND level, use the NVMe Sanitize protocols on the right."] = "참고: Format NVM 명령은 네임스페이스를 논리적으로 삭제합니다. 컨트롤러 NAND 수준의 완전한 데이터 삭제에는 오른쪽의 NVMe Sanitize 프로토콜을 사용하세요.",
            ["NVMe Sanitize bypasses standard logical volume blocks, initiating a hardware-level flash erase. This action permanently destroys all encryption keys (Crypto Erase) or physically clears all NAND cells (Block Erase)."] = "NVMe Sanitize는 표준 논리 볼륨 블록을 우회해 하드웨어 수준 플래시 삭제를 시작합니다. 이 작업은 모든 암호화 키를 영구 파기하거나(Crypto Erase) 모든 NAND 셀을 물리적으로 삭제합니다(Block Erase).",
            ["Instantly destroys the internal media encryption key. All NAND data immediately becomes unreadable cipher."] = "내부 미디어 암호화 키를 즉시 파기하여 모든 NAND 데이터를 즉시 읽을 수 없는 암호문으로 만듭니다.",
            ["Create, delete, format, and resize partition volumes while protecting operating system system integrity."] = "운영체제 무결성을 보호하면서 파티션 볼륨 생성, 삭제, 포맷, 크기 조정을 수행합니다.",
            ["Generate professional PDF wipe certificates, audit sanitization runs, and export JSON database logs."] = "전문 삭제 인증서를 생성하고 삭제 실행을 감사하며 JSON 데이터베이스 로그를 내보냅니다.",
            ["DiskGuardian Storage Security Center ??Enterprise Audit Compliant"] = "DiskGuardian 스토리지 보안 센터 - 기업 감사 준수",
            ["Permanently sanitize storage devices using certified overwrite algorithms. Destroyed data cannot be recovered."] = "인증된 덮어쓰기 알고리즘으로 저장 장치를 영구 삭제합니다. 삭제된 데이터는 복구할 수 없습니다.",
            ["Overwrites MBR, partition tables, and directory headers. Fast but data might be recoverable using deep forensic tools."] = "MBR, 파티션 테이블, 디렉터리 헤더를 덮어씁니다. 빠르지만 고급 포렌식 도구로 데이터가 복구될 수 있습니다.",
            ["Fills all sectors of the target storage drive with 0x00 pattern. Prevents software recovery methods."] = "대상 저장 드라이브의 모든 섹터를 0x00 패턴으로 채워 소프트웨어 복구를 방지합니다.",
            ["You are about to securely wipe all partition tables, system directories, and user files stored on the target storage device. This operation is permanent and data cannot be recovered by any means."] = "대상 저장 장치의 모든 파티션 테이블, 시스템 디렉터리, 사용자 파일을 보안 삭제하려고 합니다. 이 작업은 영구적이며 어떤 방법으로도 복구할 수 없습니다.",
            ["째C"] = "°C"
        };

        private string _language = English;

        public static LocalizationService Instance { get; } = new();

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Language => _language;

        public string this[string key] => Translate(key);

        public IReadOnlyList<string> SupportedLanguages { get; } = new[] { English, Korean };

        public void Initialize(GlobalSettings settings)
        {
            SetLanguage(settings.SelectedLanguage);
        }

        public void SetLanguage(string language)
        {
            if (!_resources.ContainsKey(language))
            {
                language = English;
            }

            if (_language == language)
            {
                return;
            }

            _language = language;
            CultureInfo.CurrentUICulture = language == Korean ? new CultureInfo("ko-KR") : new CultureInfo("en-US");
            OnPropertyChanged(nameof(Language));
            OnPropertyChanged("Item[]");
        }

        public string Translate(string key)
        {
            if (_resources.TryGetValue(_language, out var active) && active.TryGetValue(key, out string? value))
            {
                return value;
            }

            return _resources[English].TryGetValue(key, out string? fallback) ? fallback : key;
        }

        public void ApplyTo(DependencyObject root)
        {
            if (root == null)
            {
                return;
            }

            if (root is TextBlock textBlock)
            {
                string original = GetOriginal(textBlock, OriginalTextProperty, textBlock.Text);
                textBlock.Text = TranslateLiteral(original);
            }
            else if (root is ContentControl contentControl && contentControl.Content is string content)
            {
                string original = GetOriginal(contentControl, OriginalContentProperty, content);
                contentControl.Content = TranslateLiteral(original);
            }

            int childCount = 0;
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                if (child is DependencyObject dependencyObject)
                {
                    ApplyTo(dependencyObject);
                    childCount++;
                }
            }

            if (childCount == 0)
            {
                if (root is not Visual and not Visual3D)
                {
                    return;
                }

                int visualChildren = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
                for (int i = 0; i < visualChildren; i++)
                {
                    ApplyTo(System.Windows.Media.VisualTreeHelper.GetChild(root, i));
                }
            }
        }

        private string TranslateLiteral(string original)
        {
            if (_language != Korean)
            {
                return original;
            }

            return _koLiterals.TryGetValue(original.Trim(), out string? translated) ? translated : original;
        }

        private static string GetOriginal(DependencyObject target, DependencyProperty property, string current)
        {
            if (target.GetValue(property) is string original)
            {
                return original;
            }

            target.SetValue(property, current);
            return current;
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
