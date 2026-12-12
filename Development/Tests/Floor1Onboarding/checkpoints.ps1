# PowerShell 7: exercise the owning methods without a game process or a real save.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../../Assets/Scripts/Runtime'
$state = Get-Content -Raw -Encoding utf8 -LiteralPath "$root/Core/GameStateManager.cs"
$frogs = Get-Content -Raw -Encoding utf8 -LiteralPath "$root/Entities/BugFrogManager.cs"
$save = Get-Content -Raw -Encoding utf8 -LiteralPath "$root/Core/GameSaveSystem.cs"
$player = Get-Content -Raw -Encoding utf8 -LiteralPath "$root/Player/PlayerFPSController.cs"
$station = Get-Content -Raw -Encoding utf8 -LiteralPath "$root/Entities/InteractableStation.cs"
foreach ($text in 'BugFrogManager.Instance.CaptureState()', 'RestoreState(data.Floor1Frogs, gsm.PocketFrogCount)',
                  'data.Floor1Frogs = null;', 'ActiveBaitOrigin = gsm.ActiveBaitOrigin', 'gsm.RestoreWifiBait(') {
    if (!$save.Contains($text)) {throw "Missing checkpoint integration: $text"}
}
if (!$player.Contains('gsm.ActiveBaitOrigin = WifiBaitOrigin.Portable;') -or
    !$station.Contains('gsm.ActiveBaitOrigin = WifiBaitOrigin.Desk;')) {throw 'Bait source is ambiguous'}

function Read-CheckpointCode([string]$Source, [string]$Pattern) {
    $items = [regex]::Matches($Source,"(?ms)$Pattern")
    if ($items.Count -ne 1) {throw "Expected exactly one match: $Pattern"}
    return $items[0].Value
}
$origin = Read-CheckpointCode $state 'internal enum WifiBaitOrigin [^\r\n]*'
$bait = Read-CheckpointCode $state 'public bool FreeWifiBaitActive = .*?internal void RestoreWifiBait\(.*?^        \}'
$visual = Read-CheckpointCode $player 'private void UpdateDeployedBaitVisual\(.*?^        \}'
$quota = Read-CheckpointCode $frogs '\[System.Serializable\] public struct SavedFrog.*?internal void RestoreState\(.*?^        \}'

$source = @'
using System;
using System.Collections.Generic;
ORIGIN
public struct Vector3 {
    public float x, y, z;
    public Vector3(float x, float y, float z) {this.x=x;this.y=y;this.z=z;}
    public static bool operator ==(Vector3 a, Vector3 b) => a.Equals(b);
    public static bool operator !=(Vector3 a, Vector3 b) => !a.Equals(b);
    public override bool Equals(object obj) => base.Equals(obj);
    public override int GetHashCode() => base.GetHashCode();
}
class Quaternion { public static float Euler(float x, float y, float z) => y; }
class Time { public static float time => 0; }
class Mathf {
    public static int Clamp(int x,int a,int b) => Math.Clamp(x,a,b);
    public static float Clamp(float x,float a,float b) => Math.Clamp(x,a,b);
    public static int Min(int a,int b) => Math.Min(a,b);
    public static int Max(int a,int b) => Math.Max(a,b);
    public static float Sin(float v) => MathF.Sin(v);
}
class EconomyProgressionConfig {
    public static int GetMaxFrogsPerFloor(int p) => 10*p;
    public static int GetMaxConcurrentFrogs(int p) => 2+p;
}
class GameStateManager {
    public int CurrentFloor = 1;
    BAIT
}
class Prop {
    public bool activeSelf;
    public void SetActive(bool active) => activeSelf=active;
    public float intensity;
    public static implicit operator bool(Prop p) => p != null;
}
public class CheckpointTest {
    public enum BugFrogTier { Hopper1Dollar, Syntax2Dollar, Crash4Dollar, Hotfix8Dollar }
    class Frog {
        public Frog Npc => this;
        public Frog transform => this;
        public Vector3 SaveLanding, eulerAngles;
        public bool IsCaught;
        public BugFrogTier Tier;
        public static implicit operator bool(Frog f) => f != null;
    }
    int _totalSpawnedOnFloor=10, _ventIndex=1;
    float _spawnTimer=1.25f;
    int[] VentMouths = new int[3];
    List<Frog> _frogs = new List<Frog>();
    void ClearFrogs() => _frogs.Clear();
    void CreateFrog(BugFrogTier tier,Vector3 pos,float rot,bool emerging) {
        if (emerging) throw new Exception("Loaded frog consumed a new spawn");
        _frogs.Add(new Frog { Tier=tier, SaveLanding=pos, eulerAngles=new Vector3(0,rot,0) });
    }
    QUOTA
    Prop _deployedBaitProp, _baitLight = null;
    Vector3 propPosition;
    int created;
    void SpawnOrMoveDeployedBaitProp(Vector3 pos) {
        _deployedBaitProp = new Prop { activeSelf=true };
        propPosition=pos;
        created++;
    }
    VISUAL
    int cases;
    void Assert(bool ok,string name) { if (!ok) throw new Exception(name); cases++; }
    public static int Run() => new CheckpointTest().Check();
    int Check() {
        var p = new Vector3(4,0,9);
        _frogs.Add(new Frog { IsCaught=true });
        _frogs.Add(new Frog { Tier=BugFrogTier.Crash4Dollar, SaveLanding=p, eulerAngles=new Vector3(0,27,0) });
        var snapshot = CaptureState();
        Assert(snapshot.Issued==10 && snapshot.Alive.Length==1,"same-frame pickup");
        RestoreState(snapshot,1); RestoreState(CaptureState(),1);
        Assert(_totalSpawnedOnFloor==10 && _frogs.Count==1,"repeat load does not grow quota");
        Assert(_frogs[0].Tier==BugFrogTier.Crash4Dollar && _frogs[0].SaveLanding==p && _frogs[0].eulerAngles.y==27,"live frog");
        Assert(_ventIndex==1 && _spawnTimer==1.25f,"next vent and cooldown");
        _frogs.Clear(); RestoreState(CaptureState(),0);
        Assert(_totalSpawnedOnFloor==10 && _frogs.Count==0,"last catch stays spent");
        RestoreState(null,2); Assert(_totalSpawnedOnFloor==2,"legacy pocket");
        RestoreState(null,0); Assert(_totalSpawnedOnFloor==0,"legacy new player");
        var gsm = new GameStateManager();
        gsm.RestoreWifiBait(true, 6, gsm.ActiveBaitPosition, WifiBaitOrigin.Unknown, 0);
        UpdateDeployedBaitVisual(gsm); Assert(created==0 && gsm.FreeWifiBaitActive,"legacy desk");
        gsm.RestoreWifiBait(true, 4, p, WifiBaitOrigin.Unknown, 0);
        UpdateDeployedBaitVisual(gsm); UpdateDeployedBaitVisual(gsm);
        Assert(created==1 && propPosition==p && gsm.FreeWifiBaitTimer==4,"legacy portable, no duplicates");
        gsm.RestoreWifiBait(true, 35, p, WifiBaitOrigin.Desk, 0);
        UpdateDeployedBaitVisual(gsm); Assert(!_deployedBaitProp.activeSelf,"desk hides previous lure");
        gsm.RestoreWifiBait(true, 3, p, WifiBaitOrigin.Portable, 172);
        UpdateDeployedBaitVisual(gsm);
        Assert(_deployedBaitProp.activeSelf && gsm.ActiveBaitYaw==172,"portable pose");
        gsm.RestoreWifiBait(true, 0, p, WifiBaitOrigin.Portable, 172);
        UpdateDeployedBaitVisual(gsm); Assert(!_deployedBaitProp.activeSelf && !gsm.FreeWifiBaitActive,"expired");
        return cases;
    }
}
'@
Add-Type -TypeDefinition $source.Replace('ORIGIN',$origin).Replace('BAIT',$bait).Replace('QUOTA',$quota).Replace('VISUAL',$visual)
"PASS: $([CheckpointTest]::Run()) cases"
