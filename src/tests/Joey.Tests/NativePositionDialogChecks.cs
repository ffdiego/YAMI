using Joey.LookAndFeel;

// Window 0xF7 (004404E0, vtable 005DADE0): base counter, card centres and the 16-Update mark.
internal static class NativePositionDialogChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var dialog=new NativePositionDialog();
        check(!dialog.Select(0),"position window: no choice while opening");
        int opening=0;
        while(!dialog.Settled){dialog.Update();opening++;}
        check(opening==8,"position window: opens in 8 Updates like the yes/no base");
        check(NativePositionDialog.CardCenter(0,300,140)==(475,320) && NativePositionDialog.CardCenter(1,300,140)==(575,320),
            "position window: cards at centre -50/+50, 50 above the bottom");
        check(NativePositionDialog.FrameHeight(41)==142,"position window: text + 100, even");
        check(dialog.Select(1) && !dialog.Select(0),"position window: one choice");
        int marked=0;
        while(!dialog.Update())marked++;
        check(marked==15 && dialog.Answer==1,"position window: closes after the 16-Update mark with the card index");
        while(!dialog.Closed)dialog.Update();
        check(dialog.Closed,"position window: closes");
        // 0047FD20: six Updates along a sine of 21, 42, 64... of 128 parts of a quarter turn.
        var glide = new NativePointerGlide();
        glide.Start((700, 300), (500, 330));
        var path = Enumerable.Range(0, 6).Select(_ => glide.Update()).ToArray();
        check(path[0] == (649, 307) && path[2] == (558, 321) && path[5] == (500, 330) && !glide.Active, "V42 the arrows take the pointer to a card in six Updates");
    }
}
