using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using SuperpowerGame.Encounter;
using SuperpowerGame.Combat.Data;
namespace SuperpowerGame.Tests;
public partial class EncounterSmokeTests : Node
{
    private int _checks;
    private CombatEncounter _level=null!;
    public override async void _Ready()
    {
        try
        {
            _level=GD.Load<PackedScene>("res://scenes/encounter/EarthTrial.tscn").Instantiate<CombatEncounter>(); _level.LocalInputEnabled=false; AddChild(_level); await Frames(20);
            Check(_level.State==EncounterState.Ready && _level.Enemies.Count==0,"trial waits for explicit start");
            _level.Begin(); await Frames(3);
            Check(_level.Enemies.Count==7 && _level.Enemies.All(e=>e.Combat.Health.Current==10),"first wave contains seven fragile attack-only enemies");
            var first=_level.Enemies[0]; var start=first.Position; await Frames(60);
            Check(first.Position.DistanceTo(start)>0.5f,"enemy moves through native character physics");
            if(DisplayServer.GetName()!="headless" && OS.GetCmdlineUserArgs().Contains("--encounter-capture"))
            { await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); GetViewport().GetTexture().GetImage().SavePng("res://.tools/earth-trial.png"); }
            _level.Player.Caster.Mana.TrySpend(50); await Frames(60);
            Check(_level.Player.Caster.Mana.CurrentMana>200,"encounter restores mana during a casting pause");
            DefeatWave(); await Frames(370);
            Check(_level.Stage==1 && _level.Enemies.Count==3 && _level.Enemies.All(e=>e.Combat.Health.Current==140),"clearing swarm advances to three tougher guardians");
            await Frames(300);
            Check(_level.World.Casts.Any(c=>c.SpellKey==EncounterRules.Shield.Key),"guardians create real timed defensive spell bodies");
            _level.Player.Combat.Reset(); DefeatWave(); await Frames(370);
            Check(_level.Stage==2 && _level.Enemies.Count==1 && _level.Enemies[0].Combat.Health.Current==650,"clearing guardians starts the boss encounter");
            _level.Player.GlobalPosition=new(0,0.05f,-6);
            var actions=new HashSet<string>(); var castKeys=new HashSet<string>();
            for(int i=0;i<1500;i++) { if(i%20==0) _level.Player.Combat.Reset(); actions.Add(_level.Enemies[0].Preparing); foreach(var cast in _level.World.Casts) castKeys.Add(cast.SpellKey); await Frames(1); }
            GD.Print("Boss observed: "+string.Join(", ",actions));
            Check(actions.Contains("FAN VOLLEY") && actions.Contains("HEAVY LANCE") && actions.Contains("BOULDER - MOVE!"),"boss telegraphs all three distinct abilities");
            GD.Print("Boss cast keys: "+string.Join(", ",castKeys));
            Check(castKeys.Contains(EncounterRules.Fan.Key) && castKeys.Contains(EncounterRules.Lance.Key) && castKeys.Contains(EncounterRules.Boulder.Key),"boss commits all three abilities through the shared world");
            DefeatWave(); await Frames(4); Check(_level.State==EncounterState.Victory,"boss defeat produces victory");
            _level.Retry(); await Frames(5); Check(_level.State==EncounterState.Ready && _level.Enemies.Count==0 && _level.World.Bodies.Count==0,"retry clears enemies, spells and encounter progression");
            _level.Begin(); await Frames(3); _level.Player.Combat.Apply(new(0,CombatDamageKind.Impact,1000,Vector3.Zero)); await Frames(3);
            Check(_level.State==EncounterState.Defeat && _level.Enemies.All(e=>!e.Enabled),"player death ends the encounter and stops enemies");
            _level.Retry(); await Frames(4); Check(_level.Player.Combat.IsAlive && _level.Player.Caster.Mana.CurrentMana==250,"retry restores player health and mana");
            _level.QueueFree(); await Frames(5); GC.Collect(); GC.WaitForPendingFinalizers(); await Frames(4);
            GD.Print($"PASS: {_checks} staged encounter/enemy/retry checks using Godot 4.5 / Jolt."); GetTree().Quit();
        }
        catch(Exception e) { GD.PushError($"FAIL after {_checks} encounter checks: {e}"); GetTree().Quit(1); }
    }
    private void DefeatWave() { foreach(var enemy in _level.Enemies) enemy.Combat.Apply(new(0,CombatDamageKind.Impact,10000,Vector3.Zero)); }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame); }
    private void Check(bool value,string message) { if(!value) throw new Exception(message); GD.Print($"  OK {++_checks}: {message}"); }
}
