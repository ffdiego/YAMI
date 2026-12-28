using YAMI.Core;
using YAMI.LookAndFeel;

internal static class LiveExclusionChecks
{
    public static void Run(Action<bool,string> check)
    {
        check(NativeExclusionDestination.Center(true)==new CardPoint(762,308) &&
              NativeExclusionDestination.Center(false)==new CardPoint(292,292),
            "V26: region 0F native destination pair");
        int[] cosine=NativeCosineCapture.GenerateTable();
        foreach(int side in new[]{0,1})
        {
            var template=new Card(77,77,"Warrior","",(15u<<20)|(2u<<29)|(4u<<25)|(100u<<9)|100u);
            var d=Duel.FromPartialObservation(side,[template],new Card?[5],new Card?[5],8000,
                side0Deck:side==0?[template]:[],side1Deck:side==1?[template]:[],
                side0Graveyard:side==0?[template]:[],side1Graveyard:side==1?[template]:[]);
            var events=new List<DuelBanishment>();
            d.CardBanished+=events.Add;
            var q=d.CreatePrimitiveActionQueue();
            d.TryCaptureCardTarget(side,DuelZone.Deck,0,out var deck);
            d.TryCaptureCardTarget(side,DuelZone.Hand,0,out var hand);
            d.TryCaptureCardTarget(side,DuelZone.Graveyard,0,out var grave);
            q.EnqueueBatch([new BanishCommand(side,deck),new BanishCommand(side,deck),
                new BanishCommand(side,hand),new BanishCommand(side,grave)]);
            check(events.Count==0,"V26: no event before execution");
            for(int i=0;i<100&&q.IsBusy;i++)q.Tick();
            check(!q.IsBusy && d.Banished(side).Count==3 && events.Count==3 &&
                events[0]==new DuelBanishment(side,DuelZone.Deck,template) &&
                events[1]==new DuelBanishment(side,DuelZone.Hand,null){Moved=template,Index=0} &&
                events[2].Side==side && events[2].Source==DuelZone.Graveyard &&
                events[2].VisibleCard==template,
                "V26: applied only, public grave source, masked hand; a card from the Deck lands face-up (V72)");
            // Lightforce Sword: out of the hand and off the field, but not among the cards removed from play.
            var kept=Duel.FromPartialObservation(side,[template,template],new Card?[5],new Card?[5],8000);
            var gone=new List<DuelBanishment>();
            kept.CardBanished+=gone.Add;
            var keepQueue=kept.CreatePrimitiveActionQueue();
            int owner=kept.HandFor(side).Count==2?side:1-side;
            kept.TryCaptureCardTarget(owner,DuelZone.Hand,1,out var second);
            keepQueue.EnqueueBatch([new SetAsideFromHandCommand(owner,second,9,template)]);
            for(int i=0;i<100&&keepQueue.IsBusy;i++)keepQueue.Tick();
            check(gone.Count==1 && gone[0]==new DuelBanishment(owner,DuelZone.Hand,null){Moved=template,Index=1} && kept.SetAsideCount(owner)==1 && kept.SetAside(owner).Single().Id==template.Id &&
                kept.SetAsideCount(1-owner)==0 && kept.Banished(owner).Count==0 && kept.HandFor(owner).Count==1,
                "V26: a card kept outside the field leaves the hand face-down, for the viewer to see it go");
            foreach(var e in events)
            {
                var start=NativeExclusionDestination.Start(e.Side,e.VisibleCard is not null,77);
                check((start.Descriptor&0x3f)==(0x1e|side) &&
                    start.VisibleCardArgument==(e.VisibleCard is null?0u:77u),"V26: destination and masked argument");
                var timeline=new NativeExclusionTimeline(start);
                int draws=0;
                while(timeline.Active)
                {
                    var frame=timeline.Draw(NativeExclusionDestination.Center(side==0),50,72,0,cosine,
                        NativeExclusionResources.ExpectedSize);
                    check(frame.HasValue && !timeline.BlocksRelease,"V26: visual lifetime never gates queue");
                    draws++;
                }
                check(draws==24 && !timeline.Active,"V26: terminal 24 Draws");
            }
        }
    }
}
