using Godot;
using System;
using VLKT.Core;
using VLKT.Net;

public partial class QuestSmoke : Node
{
    public override void _Ready()
    {
        using var net = new CoopNetworkManager();
        try
        {
            net.Content = ContentDatabase.LoadFromDirectory(ProjectSettings.GlobalizePath("res://Content"));
            var s = new PlayerSession { PeerId = 1 };
            net.Sessions.Add(1,s);
            var env = net.BuildRepeatableEnv(s);
            var st = env.State;
            s.Entity.SectId="thuy_yen";
            s.Entity.Branch="vu_tien";
            foreach (string npc in new[]{"n022","n023","n024","n0EN","n022","n025","n026"}) net.ActionNpcTalk(1,npc);
            for (int i=0;i<10;i++) TanThuRules.OnKill(env,"n00I");
            foreach (string npc in new[]{"n022","n027","n028","n029"}) net.ActionNpcTalk(1,npc);
            if (!st.TanThuRewardGiven || env.CountItem(1019)!=1) throw new Exception($"Starter stage {st.TanThuStage}");
            st.DaTauPoints=1000;
            for (int i=0;i<14;i++) net.ActionRepeatableQuest(1,38);
            foreach (int id in DaTauRules.MilestoneGear)
                if (id!=0 && env.CountItem(id)!=1) throw new Exception($"Missing gear {id}");
            net.ActionRepeatableQuest(1,123);
            SuMonRules.Choose(env, 0);
            if (!env.GiveItem(201) || !SuMonRules.EnterMatThat(env).Ok || !SuMonRules.CompleteInMatThat(env).Ok || st.SuMonPoints!=SuMonRules.EarnRate || env.CountItem(201)!=0)
                throw new Exception("Chamber failed");
            GD.Print($"PASS starter={st.TanThuStage} milestones={st.DaTauMilestone} chamber={st.SuMonPoints}");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
}
