using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using DiskGuardian.Models;

namespace DiskGuardian.Services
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
