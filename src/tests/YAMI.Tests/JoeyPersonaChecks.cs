using YAMI.AI;
using YAMI.LookAndFeel;

/// <summary>I06: Joey's persona decisions (moved from LookAndFeel; same values as V31).</summary>
internal static class JoeyPersonaChecks
{
    public static void Run(Action<bool,string> check)
    {
        // The shared Reject helper accepts InvalidDataException only.
        // A missing injected RNG sample is an argument error, not corrupt DAT.
        void RejectArgument(Action action,string name)
        {
            try { action(); }
            catch (ArgumentException) { check(true,name); return; }
            check(false,name);
        }
        var r=JoeyPersona.Summon(true,0x51,2400,1,null);
        check(r.Kind==PersonaSummonKind.Signature&&
            NativeJoeyBustAssets.SignatureManifest(r.Signature)==@"j\bust_up\summon.txt"&&r.ImmediateSound==0x2000000b&&
            !r.UsesPresentationRandom,"V31: signature bypasses ordinary reaction/RNG");
        check(NativeJoeyBustAssets.SignatureManifest(JoeyPersona.Summon(true,0x2e8,0,5,null).Signature)==
            @"j\bust_up\summon2.txt","V31: second signature ID, identity not assumed");
        check(JoeyPersona.Summon(false,0x51,2400,1,null).ReactionNumber==1,
            "V31: signature path applies only to selected native side");
        check(JoeyPersona.Summon(false,1,1990,1,null).Kind==PersonaSummonKind.SoundOnly&&
            JoeyPersona.Summon(false,1,2000,2,null).ReactionNumber==1,
            "V31: opposite-side threshold");
        check(JoeyPersona.Summon(false,1,100,4,null).ImmediateSound==0x10000058&&
            JoeyPersona.Summon(false,1,100,5,null).PrimarySound==0x10000055,
            "V31: other native event types");
        check(JoeyPersona.Summon(true,1,1840,1,null).Kind==PersonaSummonKind.None,
            "V31: printed ATK below threshold");
        RejectArgument(()=>JoeyPersona.Summon(true,1,1850,1,null),"V31: RNG sample required only for strong branch");
        var strong=JoeyPersona.Summon(true,1,1850,1,0);
        check(strong.ReactionNumber==13&&strong.PrimarySound==0x10000028&&
            strong.SecondarySound==0x1000002c&&strong.ImmediateSound==0x2000000c&&strong.UsesPresentationRandom,
            "V31: strong ordinary summon has two sound requests and immediate family-2 cue");
        strong=JoeyPersona.Summon(true,1,1850,2,1);
        check(strong.PrimarySound==0x1000002a&&strong.SecondarySound==0x1000002b,
            "V31: event type and RNG bit choose different sounds");
        var jinzo=JoeyPersona.Summon(true,0x2ef,2400,1,99);
        check(jinzo.ReactionNumber==8&&jinzo.PrimarySound==0x10000065&&
            jinzo.SecondarySound==0&&jinzo.UsesPresentationRandom,
            "V31: Jinzo override still consumes RNG, suppresses secondary sound");
        var alternate=JoeyPersona.Summon(true,0x2f9,1900,2,0);
        check(alternate.ReactionNumber==8&&alternate.PrimarySound==0x10000029&&
            alternate.SecondarySound==0x1000002e,"V31: alternate strong reaction");
        check(JoeyPersona.Summon(true,0x44,1000,3,null).ReactionNumber==2&&
            JoeyPersona.Summon(true,0xf,1000,3,null).PrimarySound==0x10000061&&
            JoeyPersona.Summon(true,0x52e,1000,3,null).PrimarySound==0x1000004d,
            "V31: explicit ID overrides versus type 3 fallback");
        check((NativeJoeyBustAssets.ResultManifest(1),JoeyPersona.ResultSound(1))==(@"j\bust_up\win.txt",0x1000005du)&&
            (NativeJoeyBustAssets.ResultManifest(2),JoeyPersona.ResultSound(2))==(@"j\bust_up\lose.txt",0x10000059u)&&
            (NativeJoeyBustAssets.ResultManifest(3),JoeyPersona.ResultSound(3))==(@"j\bust_up\draw.txt",0x1000005cu),
            "V31: outcome selects bust manifest and voice");
        check(JoeyPersona.StartVariant(5)==2&&
            JoeyPersona.ResultVariant(1000,null)==0&&
            JoeyPersona.ResultVariant(1005,17)==2,
            "V31: start/result variants, no random for zero divisor");
        RejectArgument(()=>JoeyPersona.ResultVariant(1005,null),
            "V31: result RNG sample required for nonzero divisor");

        // I06: the persona draws its own samples, only where the native code does, and keeps per-duel memory.
        var draws=new List<string>();
        var joey=new JoeyPersona(group=>{draws.Add(group);return 1;},()=>17);
        joey.Summon(true,0x51,2400,1);
        joey.Summon(true,1,1000,1);
        joey.Summon(false,1,2400,1);
        check(draws.SequenceEqual(["00403310"]),"I06 strong summon draws once even for the signature, never otherwise");
        check(joey.Set(true,0)==new PersonaReaction(5,0x10000041)&&joey.Set(true,7) is null&&joey.Set(false,9) is null&&
            joey.Set(true,8) is not null,"I06 Set reaction at most once per 8 turns, own side only");
        joey.BeginDuel();
        check(joey.Set(true,0) is not null,"I06 a new duel forgets the last Set reaction");
        check(joey.Result(1,1003)==new PersonaResult(1,2,0x1000005f)&&joey.Result(3,0)==new PersonaResult(3,0,0x1000005c)&&
            joey.OpeningVariant()==2,"I06 result and opening busts with voice arithmetic");
        check(joey.Damage(false,8000,3000) is null&&joey.Damage(true,8000,3000)==new PersonaReaction(6,0x10000048)&&
            joey.Destroyed(true,2000,5)==new PersonaReaction(4,0x10000058)&&joey.Destroyed(false,2400,4)==new PersonaReaction(0,0x10000036)&&
            joey.PositionChange(false,true) is null&&joey.FlipEffect(false,true)==new PersonaReaction(4,0x10000058),
            "I06 side-relative damage, destruction, position and flip reactions");
    }
}
