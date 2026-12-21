
using UnityEngine;

public enum PotionType
{
    antidote_potion,
    healing_potion,
    strength_potion,
    speed_potion,
    invisibility_potion,
    night_vision_potion,
    levitation_potion,
    growth_potion,
    voice_changing_potion,

    spider_silk_bandage_potion,
    spider_strength_potion,
    climbing_potion,
    silence_potion,
    tracking_potion,
    suspended_thread_potion,
    spider_armor_potion,
    phantom_sound_potion,
    supreme_antidote_potion,
    regeneration_potion,
    greater_strength_potion,
    haste_potion,
    shadow_potion,
    venom_absorption_potion
}

public class PotionItem : MonoBehaviour
{
    [Header("Potion Information")]
    public PotionType potionType;

    public bool CanDeliver => !TryGetComponent<Arcana.Brewing.BottleContents>(out var bottle) || bottle.IsDeliverable;

    [Header("Order Reward")]
    public int reward_per_potion = 10;
}
