# PowerShell 7. Offline branch tests: compile the real objective + distance check
# in memory with minimal substitutes for Unity objects. Never starts the player.
$ErrorActionPreference = 'Stop'
$runtime = Join-Path $PSScriptRoot '../../../Assets/Scripts/Runtime'
$state = Get-Content -Raw -Encoding utf8 -LiteralPath "$runtime/Core/GameStateManager.cs"
$manager = Get-Content -Raw -Encoding utf8 -LiteralPath "$runtime/Entities/VibeCoderManager.cs"
$hud = Get-Content -Raw -Encoding utf8 -LiteralPath "$runtime/UI/GameUIManager.cs"
$intro = Get-Content -Raw -Encoding utf8 -LiteralPath "$runtime/UI/IntroOnboardingMessenger.cs"
if (!$hud.Contains('gsm.GetCurrentObjectiveText()')) { throw 'HUD bypasses the shared objective' }
if ($intro.Contains('Паяльник у тебя с собой')) { throw 'Intro promises an unowned item' }

function Read-ObjectiveMember([string]$Source, [string]$Pattern) {
    $items = [regex]::Matches($Source, "(?ms)^        $Pattern.*?^        \}")
    if ($items.Count -ne 1) { throw "Expected one method matching $Pattern" }
    return $items[0].Value
}
$objective = Read-ObjectiveMember $state 'public string GetCurrentObjectiveText\('
$distance = Read-ObjectiveMember $manager 'internal static bool TooCloseToBait\('
$constants = [regex]::Match($manager, 'private const float SafeBaitDistance = [\d.]+f;').Value

$source = @'
using System;
using System.Collections.Generic;
using HowToVibeCoder.Player;
namespace HowToVibeCoder.Player {
    class PlayerFPSController : Actor { public static PlayerFPSController Instance = new PlayerFPSController(); }
}
class Actor {
    public static implicit operator bool(Actor a) => a != null;
    public Actor transform => this;
    public Vector3 position;
    public CoderAIState State;
    public bool IsThrown, IsActive;
}
struct Vector3 {
    public float x, y, z;
    public static Vector3 operator -(Vector3 a, Vector3 b) =>
        new Vector3 { x=a.x-b.x, y=a.y-b.y, z=a.z-b.z };
}
enum CoderAIState { Patrolling, Subdued, Carried, SeatedAtDesk }
enum AgentVerdict { Pending, Contained }
enum OnboardingStep { CatchFrogs, BuyNet }
class ElevatorBossController { public static Actor Instance = null; }
class CampaignHud { public static CampaignHud Source = new CampaignHud(); public string ObjectiveText = "F2"; }
class LocalizationDB {
    public static int Language;
    public static string T(string ru, string en, string zh) =>
        Language == 0 ? ru : Language == 1 ? en : zh;
}
class VibeCoderManager {
    public static VibeCoderManager Instance = new VibeCoderManager();
    public List<Actor> ActiveCoders = new List<Actor>();
    DISTANCE
}
public class ObjectiveTest {
    int CurrentFloor = 1, ActiveContractIndex = -1, PocketFrogCount, Cash, BaitStock = 1, CurrentKeycardPrice = 1500;
    int TotalCodersSoldToHr, SeatedCodersCount;
    bool IsFloor2Unlocked, BossDefeated, BossEscapedPursuit = false, ElevatorRepaired, InOutage;
    bool MetVeronika, HasSolderingIron, HasElevatorKeycard, FreeWifiBaitActive, WestUnlocked;
    bool NorthUnlocked => HasSolderingIron && HasElevatorKeycard;
    Actor CarriedCoder;
    AgentVerdict Verdict;
    OnboardingStep Onboarding;
    Vector3 ActiveBaitPosition = new Vector3 { x=2 };
    int[] WeaponCatalog = {15, 0, 90};
    int GetEffectivePrice(int amount) => amount;
    string ContractProgress() => "contract";
    OBJECTIVE

    int count;
    void Expect(string fragment) {
        string actual = GetCurrentObjectiveText();
        if (!actual.Contains(fragment)) throw new Exception(fragment + " expected; got " + actual);
        count++;
    }
    public static int Run() => new ObjectiveTest().Check();
    int Check() {
        var list = VibeCoderManager.Instance.ActiveCoders;
        Expect("лестнице");
        MetVeronika = true; Expect("Поймай");
        PocketFrogCount = 1; Expect("Сдай");
        InOutage = true; Expect("P1");
        InOutage = false; PocketFrogCount = 0; Onboarding = OnboardingStep.BuyNet;
        Cash = 15; Expect("сачок");
        Cash = 0; Expect("[G]");
        BaitStock = 0; Expect("Пополни");
        WestUnlocked = true; Expect("ЯблоБуке");
        FreeWifiBaitActive = true;
        PlayerFPSController.Instance.position = new Vector3 { x=9.49f, y=15 };
        Expect("7,5 м");
        PlayerFPSController.Instance.position = new Vector3 { x=9.5f };
        Expect("Дождись");
        var npc = new Actor { IsActive = true };
        list.Add(npc); Expect("[ЛКМ]");
        npc.State = CoderAIState.Subdued; Expect("оглушённому");
        npc.IsThrown = true; Expect("[ЛКМ]");
        CarriedCoder = npc; Expect("Отнеси");
        CarriedCoder = null; FreeWifiBaitActive = false; npc.State = CoderAIState.SeatedAtDesk;
        Cash = 90; SeatedCodersCount = 1; Expect("паяльник");
        SeatedCodersCount = 0; TotalCodersSoldToHr = 1; Expect("паяльник");
        HasSolderingIron = true; list.Clear(); Expect("ЯблоБуке");
        npc.State = CoderAIState.Patrolling; list.Add(npc); Expect("$1500");
        CurrentKeycardPrice = 750; Expect("$750");
        Cash = 750; Expect("Купи пропуск");
        HasElevatorKeycard = true; Expect("щиток");
        ActiveContractIndex = 0; Expect("contract");
        ElevatorRepaired = true; Expect("Одолей");
        BossDefeated = true; Expect("вердикт");
        IsFloor2Unlocked = true; Verdict = AgentVerdict.Contained; Expect("Войди");
        CurrentFloor = 2; Expect("F2");
        CurrentFloor = 1; IsFloor2Unlocked = ElevatorRepaired = BossDefeated = false;
        ActiveContractIndex = -1; LocalizationDB.Language = 1; Expect("north lift");
        LocalizationDB.Language = 2; Expect("北侧电梯");
        return count;
    }
}
'@
Add-Type -TypeDefinition $source.Replace('DISTANCE', "$constants $distance").Replace('OBJECTIVE', $objective)
"PASS: $([ObjectiveTest]::Run()) cases"
