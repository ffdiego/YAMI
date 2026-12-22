using Joey.Cards;

namespace Joey.Core;

/// <summary>Resolved target inputs, not a native snapshot or an activation request.
/// Identity, coordinates and dynamic properties must be supplied independently.
/// GenericGuardsSatisfied is the caller's result for the unmodeled generic filter.
/// Null never means empty, face-down, type zero, or a satisfied guard.</summary>
public sealed record EquipmentTargetContext(
    int? Player = null, int? Zone = null, int? InternalIndex = null,
    ushort? ResourceId = null, bool? FaceUp = null,
    byte? DynamicType = null, byte? DynamicAttribute = null,
    bool? GenericGuardsSatisfied = null);

/// <summary>Which monsters an Equip Card fits (00579CE0); the condition itself is the card class's.</summary>
public static class EquipmentRules
{
    public static bool Supports(ushort resourceId) => EquipmentEffect.For(resourceId) is not null;

    public static NativeAiResult<bool> Eligibility(ushort resourceId, EquipmentTargetContext? target)
    {
        if (EquipmentEffect.For(resourceId) is not { } effect)
            return NativeAiResult<bool>.Unsupported("Not an Equip Card");
        if (target is null || target.Player is null || target.Zone is null ||
            target.InternalIndex is null || target.ResourceId is null || target.FaceUp is null ||
            target.DynamicType is null || target.DynamicAttribute is null || target.GenericGuardsSatisfied is null)
            return NativeAiResult<bool>.Unsupported("Equipment target context is incomplete");
        bool common = target.Player is >= 0 and <= 1 && target.Zone is >= 0 and < 5 &&
            target.InternalIndex is > 0 and <= 0xfff && target.ResourceId != ushort.MaxValue &&
            target.FaceUp.Value && target.GenericGuardsSatisfied.Value;
        return NativeAiResult<bool>.Supported(common &&
            effect.Fits(target.ResourceId.Value, target.DynamicType.Value, (CardAttribute)target.DynamicAttribute.Value));
    }
}
