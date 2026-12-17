
using UnityEngine;

public class GameManagerTester : MonoBehaviour
{
    private bool showPanel = false;
    private Vector2 scrollPosition;

    private void OnGUI()
    {
        if (GameManager.Instance == null)
            return;

        if (!showPanel)
        {
            if (GUI.Button(new Rect(20, 20, 150, 40), "Open Shop Test"))
                showPanel = true;

            return;
        }

        GUILayout.BeginArea(
            new Rect(20, 20, 400, Screen.height - 40),
            GUI.skin.box
        );

        GUILayout.BeginHorizontal();

        GUILayout.Label("MONEY & SHOP TESTING");

        if (GUILayout.Button("Close", GUILayout.Width(80)))
            showPanel = false;

        GUILayout.EndHorizontal();

        scrollPosition = GUILayout.BeginScrollView(scrollPosition);

        // MONEY
        GUILayout.Label("===== MONEY =====");
        GUILayout.Label(
            "Current Coins: " + GameManager.Instance.GetCoins()
        );

        GUILayout.Space(15);

        // SEED INVENTORY
        GUILayout.Label("===== SEED / SPORE INVENTORY =====");

        ShowSeed(SeedType.GreenHerbSeed, "Verdant Herb Seed");
        ShowSeed(SeedType.PurificationMushroomSpore, "Purifycap Spore");
        ShowSeed(SeedType.FlameHerbSeed, "Emberleaf Seed");
        ShowSeed(SeedType.GiantMushroomSpore, "Mightcap Spore");
        ShowSeed(SeedType.MoonlightHerbSeed, "Moonshade Seed");
        ShowSeed(SeedType.MutantMushroomSpore, "Shroomveil Spore");

        GUILayout.Space(15);

        // UNLOCK
        GUILayout.Label("===== UNLOCK ITEMS =====");

        ShowUnlockButton(SeedType.FlameHerbSeed, "Emberleaf Seed");
        ShowUnlockButton(SeedType.GiantMushroomSpore, "Mightcap Spore");
        ShowUnlockButton(SeedType.MoonlightHerbSeed, "Moonshade Seed");
        ShowUnlockButton(SeedType.MutantMushroomSpore, "Shroomveil Spore");

        GUILayout.Space(15);

        // SHOP
        GUILayout.Label("===== BUY SEEDS / SPORES =====");

        ShowShopButton(SeedType.GreenHerbSeed, "Verdant Herb Seed");
        ShowShopButton(SeedType.PurificationMushroomSpore, "Purifycap Spore");
        ShowShopButton(SeedType.FlameHerbSeed, "Emberleaf Seed");
        ShowShopButton(SeedType.GiantMushroomSpore, "Mightcap Spore");
        ShowShopButton(SeedType.MoonlightHerbSeed, "Moonshade Seed");
        ShowShopButton(SeedType.MutantMushroomSpore, "Shroomveil Spore");

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    // SEED INVENTORY DISPLAY

    private void ShowSeed(SeedType seed, string itemName)
    {
        int amount = GameManager.Instance.GetSeedCount(seed);

        if (amount > 0)
        {
            GUILayout.Label(itemName + ": " + amount);
        }
    }

    // UNLOCK BUTTON

    private void ShowUnlockButton(SeedType seed, string itemName)
    {
        if (!GameManager.Instance.IsUnlocked(seed))
        {
            int cost = GameManager.Instance.GetUnlockCost(seed);

            if (GUILayout.Button("Unlock " + itemName + " (" + cost + " Coins)"))
                GameManager.Instance.UnlockItem(seed);
        }
    }

    // SHOP BUTTON

    private void ShowShopButton(SeedType seed, string itemName)
    {
        if (GameManager.Instance.IsUnlocked(seed))
        {
            int price = GameManager.Instance.GetPurchasePrice(seed);

            if (GUILayout.Button("Buy " + itemName + " (" + price + " Coins)"))
                GameManager.Instance.BuySeed(seed);
        }
    }
}
