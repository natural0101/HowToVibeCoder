using System;
using System.Text.Json;
using HowToVibeCoder.Core;

public static class RankTests
{
    static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields=true };
    public sealed class SavedShift
    {
        public int Cash { get; set; }
        public int TotalCodersSoldToHr { get; set; }
        public int SeatedCodersCount { get; set; }
        public int ShinyCodersCaught { get; set; }
        public float ShiftTimer { get; set; }
        public GameStateManager.ContractSaveState Contracts { get; set; }
    }
    static int checks;
    static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    static ShiftResultRank.Result Evaluate(SavedShift s) => ShiftResultRank.Calculate(s.Contracts.TotalEarned,
        s.TotalCodersSoldToHr, s.ShinyCodersCaught);
    static void Equal(ShiftResultRank.Result a, ShiftResultRank.Result b, string message) =>
        Check(a.Score == b.Score && a.Rank == b.Rank && a.NextRank == b.NextRank && a.PointsToNextRank == b.PointsToNextRank, message);
    public static void Main()
    {
        var empty = ShiftResultRank.Calculate(0,0,0);
        Check(empty.Score == 0 && empty.Rank == "D" && empty.PointsToNextRank == 32, "empty shift");
        Check(ShiftResultRank.Calculate(99,0,0).Score == 0, "partial hundred not rounded up");
        Check(ShiftResultRank.Calculate(100,0,0).Score == 1, "complete hundred earns one");
        Check(ShiftResultRank.Calculate(199,0,0).Score == 1, "income remainder stable");
        Check(ShiftResultRank.Calculate(0,5,1).Score == 32, "HR and shiny awards add");
        var boundaries = new[] { (32,"D","C","B",72), (72,"C","B","A",128),
            (128,"B","A","S",200), (200,"A","S","S+",290), (290,"S","S+",(string)null,290) };
        foreach (var b in boundaries)
        {
            var below=ShiftResultRank.Calculate((b.Item1-1)*100,0,0);
            var exact=ShiftResultRank.Calculate(b.Item1*100,0,0);
            var above=ShiftResultRank.Calculate((b.Item1+1)*100,0,0);
            Check(below.Rank==b.Item2 && below.PointsToNextRank==1, "immediately below " + b.Item3);
            Check(exact.Rank==b.Item3 && exact.NextRank==b.Item4 && exact.PointsToNextRank==b.Item5-b.Item1, "exact " + b.Item3);
            Check(above.Rank==b.Item3, "immediately above " + b.Item3);
        }
        Equal(empty,ShiftResultRank.Calculate(int.MinValue,-1,-3),"negative corrupt save floors to zero");
        Check(ShiftResultRank.Calculate(100,1,-1).Score==5,"bad one counter cannot cancel valid counters");
        var max=ShiftResultRank.Calculate(int.MaxValue,int.MaxValue,int.MaxValue);
        Check(max.Score==34381213188L && max.Rank=="S+" && max.PointsToNextRank==0,"extreme totals do not overflow");
        var real=ShiftResultRank.Calculate(7925,0,0);
        Check(real.Score==79 && real.Rank=="B" && real.PointsToNextRank==49,"observed root victory totals");
        // Use the owning save shape: income is stored in Contracts; cash and timer are independent.
        var before = new SavedShift { Cash=317, Contracts=new GameStateManager.ContractSaveState {TotalEarned=7925},
            TotalCodersSoldToHr=4, SeatedCodersCount=2, ShinyCodersCaught=1, ShiftTimer=1210 };
        var bytes=JsonSerializer.SerializeToUtf8Bytes(before, Options);
        var reloaded=JsonSerializer.Deserialize<SavedShift>(bytes, Options);
        Equal(Evaluate(before),Evaluate(reloaded),"serialized reload preserves full result");
        reloaded.SeatedCodersCount=0;
        Equal(Evaluate(before),Evaluate(reloaded),"temporary office seats cannot change rank");
        reloaded.Cash=0; reloaded.ShiftTimer=300000;
        Equal(Evaluate(before),Evaluate(reloaded),"spending and elapsed time cannot reduce result");
        foreach (var b in boundaries)
        {
            before.Contracts.TotalEarned=b.Item1*100; before.TotalCodersSoldToHr=0;
            before.SeatedCodersCount=0; before.ShinyCodersCaught=0;
            Equal(Evaluate(before),Evaluate(JsonSerializer.Deserialize<SavedShift>(JsonSerializer.SerializeToUtf8Bytes(before, Options), Options)),"reload at "+b.Item3);
        }
        // Lift regression: use the current production travel assignment (extracted at compile time),
        // serialize its owning Contracts field, then load the resulting shift on each next floor.
        var departure=new SavedShift { Cash=1000, Contracts=new GameStateManager.ContractSaveState {
            TotalEarned=8000,CompletedContracts=3,CompletedMask=7,EarnedAtAcceptance=2000,
            ActiveIndex=2,Remaining=70,DefenseElapsed=12 } };
        var departureRank=Evaluate(departure);
        Check(departureRank.Score==80 && departureRank.Rank=="B","earned8000 baseline is B despite cash1000");
        for(int floor=2;floor<=4;floor++)
        {
            var arrival=TravelPreparation.Apply(departure);
            arrival=JsonSerializer.Deserialize<SavedShift>(JsonSerializer.SerializeToUtf8Bytes(arrival,Options),Options);
            Check(arrival.Contracts!=null && arrival.Contracts.TotalEarned==8000,"travel to floor "+floor+" preserves serialized cumulative income");
            Check(arrival.Cash==departure.Cash,"travel leaves spendable cash unchanged");
            Check(arrival.Contracts.ActiveIndex==-1 && arrival.Contracts.CompletedContracts==0 && arrival.Contracts.CompletedMask==0 && arrival.Contracts.Remaining==0 && arrival.Contracts.DefenseElapsed==0,"floor-specific contract state reset");
            Check(arrival.Contracts.EarnedAtAcceptance==8000,"fresh contract baseline starts at cumulative income");
            Equal(departureRank,Evaluate(arrival),"travel/load retains rank despite spending");
            departure=arrival;departure.Cash=0;
        }
        Console.WriteLine(JsonSerializer.Serialize(new {status="PASS",checks,reloadScope="Serialized owning save-field shape; native GameSaveSystem acceptance remains root-owned"}));
    }
}
