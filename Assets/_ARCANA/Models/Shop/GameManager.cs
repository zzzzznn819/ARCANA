
using System.Collections.Generic;
using UnityEngine;

// =========================
// Seeds and Spores
// =========================
public enum SeedType
{
    GreenHerbSeed,
    PurificationMushroomSpore,
    FlameHerbSeed,
    GiantMushroomSpore,
    MoonlightHerbSeed,
    MutantMushroomSpore
}

// =========================
// Harvested Materials
// =========================
public enum MaterialType
{
    GreenHerb,
    PurificationMushroom,
    FlameHerb,
    GiantMushroom,
    MoonlightHerb,
    MutantMushroom
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    // =========================
    // Player Coins
    // =========================

    private int coins = 50;

    // =========================
    // Inventory
    // =========================

    private Dictionary<SeedType, int> seedInventory =
        new Dictionary<SeedType, int>();

    private Dictionary<MaterialType, int> materialInventory =
        new Dictionary<MaterialType, int>();

    // =========================
    // Unlock Costs
    // =========================

    private Dictionary<SeedType, int> unlockCosts =
        new Dictionary<SeedType, int>()
    {
        { SeedType.GreenHerbSeed, 0 },
        { SeedType.PurificationMushroomSpore, 0 },
        { SeedType.FlameHerbSeed, 100 },
        { SeedType.GiantMushroomSpore, 150 },
        { SeedType.MoonlightHerbSeed, 250 },
        { SeedType.MutantMushroomSpore, 300 }
    };

    // =========================
    // Purchase Prices
    // =========================

    private Dictionary<SeedType, int> purchasePrices =
        new Dictionary<SeedType, int>()
    {
        { SeedType.GreenHerbSeed, 20 },
        { SeedType.PurificationMushroomSpore, 25 },
        { SeedType.FlameHerbSeed, 30 },
        { SeedType.GiantMushroomSpore, 35 },
        { SeedType.MoonlightHerbSeed, 40 },
        { SeedType.MutantMushroomSpore, 50 }
    };

    // =========================
    // Unlocked Items
    // =========================

    private HashSet<SeedType> unlockedSeeds =
        new HashSet<SeedType>();

    // =========================
    // Unity Initialization
    // =========================

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(gameObject);

        // Initialize seed inventory
        foreach (SeedType seed in
            System.Enum.GetValues(typeof(SeedType)))
        {
            seedInventory[seed] = 0;
        }

        // Initialize material inventory
        foreach (MaterialType material in
            System.Enum.GetValues(typeof(MaterialType)))
        {
            materialInventory[material] = 0;
        }

        // Initial unlocked items
        unlockedSeeds.Add(SeedType.GreenHerbSeed);
        unlockedSeeds.Add(
            SeedType.PurificationMushroomSpore);

        Debug.Log("Game System Initialized!");
        Debug.Log("Starting Coins: " + coins);
    }

    // =========================
    // Coin System
    // =========================

    public int GetCoins()
    {
        return coins;
    }

    public void AddCoins(int amount)
    {
        if (amount <= 0) return;

        coins += amount;

        Debug.Log("Coins +" + amount);
        Debug.Log("Current Coins: " + coins);
    }

    public bool SpendCoins(int amount)
    {
        if (amount <= 0 || coins < amount)
        {
            Debug.Log("Not enough coins!");
            return false;
        }

        coins -= amount;

        Debug.Log("Coins -" + amount);
        Debug.Log("Current Coins: " + coins);

        return true;
    }

    // =========================
    // Order System
    // =========================

    public static int GetOrderReward(bool special) => special ? 80 : 30;

    public void CompleteOrder(bool special, int amount = 1)
    {
        if (amount <= 0) return;

        int reward = GetOrderReward(special);

        AddCoins(reward * amount);

        Debug.Log("Order Completed!");
    }

    // =========================
    // Seed Inventory
    // =========================

    public void AddSeed(SeedType seed, int amount = 1)
    {
        if (amount <= 0) return;

        seedInventory[seed] += amount;

        Debug.Log(seed + " +" + amount);
    }

    public bool UseSeed(SeedType seed, int amount = 1)
    {
        if (amount <= 0) return false;

        if (seedInventory[seed] < amount)
        {
            Debug.Log("Not enough seeds!");
            return false;
        }

        seedInventory[seed] -= amount;

        Debug.Log(seed + " -" + amount);

        return true;
    }

    public int GetSeedCount(SeedType seed)
    {
        return seedInventory[seed];
    }

    // =========================
    // Harvested Material Inventory
    // =========================

    public void AddMaterial(
        MaterialType material, int amount = 1)
    {
        if (amount <= 0) return;

        materialInventory[material] += amount;

        Debug.Log(material + " +" + amount);
    }

    public bool UseMaterial(
        MaterialType material, int amount = 1)
    {
        if (amount <= 0) return false;

        if (materialInventory[material] < amount)
        {
            Debug.Log("Not enough materials!");
            return false;
        }

        materialInventory[material] -= amount;

        Debug.Log(material + " -" + amount);

        return true;
    }

    public int GetMaterialCount(MaterialType material)
    {
        return materialInventory[material];
    }

    // =========================
    // Harvest System
    // =========================

    public void Harvest(
        MaterialType material, int amount = 1)
    {
        AddMaterial(material, amount);

        Debug.Log("Harvest Successful!");
    }

    // =========================
    // Unlock System
    // =========================

    public bool IsUnlocked(SeedType seed)
    {
        return unlockedSeeds.Contains(seed);
    }

    public int GetUnlockCost(SeedType seed)
    {
        return unlockCosts[seed];
    }

    public bool UnlockItem(SeedType seed)
    {
        if (!unlockCosts.ContainsKey(seed))
            return false;

        if (IsUnlocked(seed))
        {
            Debug.Log("Item Already Unlocked!");
            return false;
        }

        int cost = unlockCosts[seed];

        if (!SpendCoins(cost))
        {
            Debug.Log("Not Enough Coins to Unlock!");
            return false;
        }

        unlockedSeeds.Add(seed);

        Debug.Log(seed + " Unlocked!");

        return true;
    }

    // =========================
    // Shop System
    // =========================

    public int GetPurchasePrice(SeedType seed)
    {
        return purchasePrices[seed];
    }

    public bool BuySeed(SeedType seed)
    {
        if (!IsUnlocked(seed))
        {
            Debug.Log("This Item is Locked!");
            return false;
        }

        int price = purchasePrices[seed];

        if (!SpendCoins(price))
        {
            Debug.Log("Not Enough Coins to Purchase!");
            return false;
        }

        AddSeed(seed, 1);

        Debug.Log("Purchase Successful: " + seed);

        return true;
    }
}
