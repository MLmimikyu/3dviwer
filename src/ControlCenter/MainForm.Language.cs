using System.Text.RegularExpressions;
using ControlCenter.Modules;

namespace ControlCenter;

public sealed partial class MainForm
{
    // Korean text used in the code → English. Kept short so English fits the same fixed layout.
    private static readonly Dictionary<string, string> Translations = new(StringComparer.Ordinal)
    {
        // Title bar and target picker
        ["서랍 접기"] = "Collapse drawer", ["패널 크기 전환"] = "Toggle panel size", ["종료"] = "Close",
        ["먼저 사용할 창을 선택하세요"] = "Select a window to use first", ["대상 창"] = "Target",
        ["전체 ON"] = "All ON", ["전체 OFF"] = "All OFF",
        ["모든 보정 켜기"] = "Turn on all corrections", ["모든 보정 끄기"] = "Turn off all corrections",
        // Tabs
        ["통합보정"] = "Corrections", ["녹화"] = "Recording", ["자동맞춤"] = "Auto-fit", ["데이터"] = "Data", ["기록"] = "History",
        // Corrections · display
        ["화면 보정"] = "Display correction", ["밝기 · 색상"] = "Brightness · Color", ["밝기 보정 강도"] = "Brightness strength",
        ["색상 모드"] = "Color mode", ["밝기 판정 기준"] = "Dark threshold", ["중앙 기준점 표시"] = "Show center point",
        ["보정 켜기"] = "Turn on", ["보정 끄기"] = "Turn off", ["기본값으로"] = "Reset",
        // Corrections · mouse
        ["마우스 보정"] = "Mouse correction", ["마우스 절대 속도 제한"] = "Mouse speed limit", ["절대 속도 상한"] = "Speed cap",
        ["절대 감도"] = "Sensitivity", ["부드러움"] = "Smoothing", ["마우스 보정 시작"] = "Start",
        ["마우스 보정 중지"] = "Stop", ["입력 전송 실패"] = "Input send failed",
        // Color modes (same order as CalmFilter.ColorFilterModes.Names)
        ["자동 균형"] = "Auto balance", ["어두운 장면 밝힘"] = "Brighten dark scenes", ["블루라이트 감소"] = "Reduce blue light",
        ["따뜻한 색상 고정"] = "Fixed warm tone", ["밝은 장면 눈부심 완화"] = "Reduce glare", ["붉은색 편향 완화"] = "Reduce red cast",
        ["녹색 편향 완화"] = "Reduce green cast", ["보라색 편향 완화"] = "Reduce purple cast", ["중립 회색"] = "Neutral gray",
        // Recording
        ["현재 창 녹화"] = "Record current window", ["녹화 제어"] = "Recording controls", ["마우스 커서 포함"] = "Include mouse cursor",
        ["● 녹화 시작"] = "● Start", ["일시정지"] = "Pause", ["■ 녹화 정지"] = "■ Stop", ["계속"] = "Resume", ["대기 중"] = "Idle",
        ["● 녹화 중"] = "● Recording", ["Ⅱ 일시정지"] = "Ⅱ Paused", ["MP4 저장 중…"] = "Saving MP4…",
        ["저장 완료 · 분석 준비 중…"] = "Saved · preparing analysis…", ["녹화 실패"] = "Recording failed",
        ["저장된 분석 결과 확인 중…"] = "Checking saved analysis…", ["저장된 분석 결과 불러옴"] = "Loaded saved analysis",
        ["분석 완료"] = "Analysis complete", ["분석 실패"] = "Analysis failed", ["녹화할 창을 선택하세요"] = "Select a window to record",
        // Data
        ["영상 분석"] = "Video analysis", ["기존 영상 분석"] = "Analyze video", ["분석 결과 JSON 열기"] = "Open analysis JSON",
        ["최근 분석 결과 JSON 저장"] = "Save latest analysis JSON", ["보정 설정"] = "Correction settings",
        ["현재 설정 JSON 저장"] = "Save settings JSON", ["설정 JSON 불러오기"] = "Load settings JSON", ["로컬 폴더"] = "Local folders",
        ["개인정보 데이터 폴더 열기"] = "Open data folder", ["테스트 영상 폴더 열기"] = "Open test videos", ["폴더 열기"] = "Open folder",
        ["테스트 영상 폴더를 찾을 수 없습니다."] = "Could not find the test videos folder.",
        // Module slots
        ["미완성 · 개발 예정"] = "Not built yet · planned", ["모듈 연결 오류"] = "Module error",
        ["미완성 기능입니다. 담당 개발자가 구현한 뒤 이 영역에 연결됩니다."] = "Not built yet. It appears here once its developer adds the module.",
        ["FOV 보정"] = "FOV correction", ["자동맞춤 모듈"] = "Auto-fit module",
        // Auto-fit
        ["데이터 탭에서 영상을 분석하거나 분석 결과를 저장하세요."] = "Analyze a video or save a result in the Data tab.",
        ["저장된 분석 결과"] = "Saved analysis results", ["보정 설정 HEX"] = "Correction settings HEX",
        ["선택한 결과 적용"] = "Apply selected result", ["분석 JSON 여러 개 추가"] = "Add analysis JSON files", ["누적 초기화"] = "Clear list",
        ["누적할 분석 결과 선택"] = "Choose analysis results to add", ["누적 분석 목록을 초기화했습니다."] = "Cleared the analysis list.",
        ["영상 분석 기반 자동맞춤"] = "Auto-fit from video analysis", ["HEX 가져오기"] = "Import HEX", ["HEX 내보내기"] = "Export HEX",
        ["HEX 보정 설정을 적용했습니다."] = "Applied the HEX settings.", ["선택된 HEX를 복사해 공유할 수 있습니다."] = "Copy the selected HEX to share it.",
        ["분석 결과 폴더를 읽지 못했습니다."] = "Could not read the analysis folder.", ["분석 결과를 읽는 중입니다."] = "Reading analysis results…",
        ["이 파일에 자동맞춤에 사용할 샘플이 없습니다."] = "This file has no samples for auto-fit.",
        ["분석 결과를 적용했습니다."] = "Applied the analysis result.", ["분석 결과를 적용하지 못했습니다."] = "Could not apply the analysis result.",
        ["이전 폴더"] = "old folder", ["현재 보정 설정 저장"] = "Save correction settings", ["보정 설정 저장"] = "Save settings", ["보정 설정 불러오기"] = "Load settings",
        ["마우스 속도 단위가 같은 분석 결과를 선택하세요."] = "Choose analysis results that use the same mouse speed unit.",
        ["보정 설정이 비어 있습니다."] = "The settings are empty.", ["범위를 벗어난 보정 설정이 있습니다."] = "A setting is out of range.",
        // History
        ["설정 변경 기록"] = "Settings history",
        ["보정을 켤 때의 수치와 켜진 동안 바꾼 설정을 최근 순으로 보여줍니다."] = "Values at switch-on and changes while on, newest first.",
        ["기록 폴더 열기"] = "Open history folder", ["기록 삭제"] = "Delete history", ["아직 바꾼 설정이 없습니다."] = "No settings changed yet.",
        ["오늘"] = "Today", ["화면"] = "Display", ["마우스"] = "Mouse", ["켬"] = "on", ["끔"] = "off",
        ["중앙 기준점"] = "Center point", ["표시"] = "Shown", ["숨김"] = "Hidden", ["켜짐"] = "On", ["꺼짐"] = "Off",
        ["저장된 설정 변경 기록을 모두 삭제합니다. 삭제한 기록은 되돌릴 수 없습니다.\n계속할까요?"] =
            "This deletes all saved settings history. It cannot be undone.\nContinue?"
    };

    private static readonly Regex AnalysisProgress = new(@"^영상 분석 중… (\d+)%$", RegexOptions.Compiled);
    private readonly Button languageButton = new()
    {
        Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(26, 40, 61), ForeColor = Accent,
        Font = new Font(UiFont, 9.5F, FontStyle.Bold), Margin = new Padding(1, 9, 1, 9), Cursor = Cursors.Hand, UseVisualStyleBackColor = false
    };

    private static string L(string korean) => ControlCenterLanguage.Text(korean);

    private void InitializeLanguage()
    {
        languageButton.FlatAppearance.BorderSize = 0;
        languageButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(42, 67, 98);
        languageButton.Click += (_, _) => ControlCenterLanguage.Set(
            ControlCenterLanguage.IsEnglish ? UiLanguage.Korean : UiLanguage.English);
        ControlCenterLanguage.Changed += ApplyLanguage;
        FormClosed += (_, _) => ControlCenterLanguage.Changed -= ApplyLanguage;
        ApplyLanguage();
    }

    /// <summary>Switches every screen, then refreshes the text that is built at run time.</summary>
    private void ApplyLanguage()
    {
        // The button names the language it switches to.
        languageButton.Text = ControlCenterLanguage.IsEnglish ? "한" : "EN";
        languageButton.AccessibleName = ControlCenterLanguage.IsEnglish ? "한국어로 전환" : "Switch to English";
        // Only the visible UI: the hidden feature controls keep their own text, which some of them compare against.
        ControlCenterLanguage.Apply(shell);
        ControlCenterLanguage.Apply(drawerPopup);
        foreach (var section in integratedSections) UpdateAccordionHeader(section);
        colorModeButton.Text = L(CalmFilter.ColorFilterModes.Names[colorModeIndex]);
        UpdateTargetMessage();
        RefreshStatus();
        if (historyPage.Visible) RefreshHistoryView();
        historyList.Invalidate();
    }

    private void UpdateTargetMessage()
    {
        if (targetPicker.SelectedItem is not MotionSickness.Common.WindowChoice selected)
        {
            targetMessage.Text = L("먼저 사용할 창을 선택하세요");
            return;
        }
        string title = selected.Title.Length > 20 ? selected.Title[..20] + "…" : selected.Title;
        targetMessage.Text = ControlCenterLanguage.Pick("선택된 창  ·  ", "Selected  ·  ") + title;
    }

    /// <summary>Recording status comes from the recorder in Korean; known phrases are shown in English when needed.</summary>
    private static string TranslateRecorderStatus(string status)
    {
        if (!ControlCenterLanguage.IsEnglish) return status;
        var progress = AnalysisProgress.Match(status);
        return progress.Success ? $"Analyzing video… {progress.Groups[1].Value}%" : L(status);
    }
}
