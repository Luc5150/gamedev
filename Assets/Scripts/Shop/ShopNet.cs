using Unity.Netcode;
using UnityEngine;

public partial class ShopNet : NetworkBehaviour
{
    public const string CreditsKey = "Shop_Credits";
    public const string TokensKey = "Shop_FreeUpgrades";
    public const int RunsPerFreeUpgrade = 3;

    public struct Offer
    {
        public string Name;
        public string Blurb;
        public ItemKind Kind;
        public int Price;
    }

    public static readonly Offer[] Items =
    {
        new Offer { Name = "Flare", Blurb = "Throw it. Very bright. Very noticeable", Kind = ItemKind.Flare, Price = 2 },
        new Offer { Name = "Noise decoy", Blurb = "Throw it. It beeps for a while", Kind = ItemKind.Decoy, Price = 3 },
        new Offer { Name = "Laser pointer", Blurb = "Click to toggle. A small red dot", Kind = ItemKind.LaserPointer, Price = 3 },
        new Offer { Name = "Megaphone", Blurb = "Click to HONK. Makes you louder", Kind = ItemKind.Megaphone, Price = 4 },
        new Offer { Name = "Dynamite", Blurb = "Throw it. Short fuse. Changes the scenery", Kind = ItemKind.Dynamite, Price = 3 },
        new Offer { Name = "Knockback gun", Blurb = "Click to shove whatever you aim at", Kind = ItemKind.KnockbackGun, Price = 4 },
        new Offer { Name = "BIG HAMMER", Blurb = "Click: BONK. Heavy, loud, built for one job", Kind = ItemKind.BigHammer, Price = 15 }
    };

    public static readonly int[] UpgradePrices = { 5, 8, 12 };

    public const string TrainKey = "Shop_Train";

    public struct TrainOffer
    {
        public string Name;
        public string Blurb;
        public int Bit;
        public int Price;
    }

    public static readonly TrainOffer[] TrainOffers =
    {
        new TrainOffer { Name = "Loud horn", Blurb = "Press J on the train: HONK. Very loud", Bit = TeamTrain.UpgradeHorn, Price = 4 },
        new TrainOffer { Name = "Floodlights", Blurb = "Big lamps on the front and back of the train", Bit = TeamTrain.UpgradeFloodlights, Price = 5 },
        new TrainOffer { Name = "Hiding crate", Blurb = "A crate on the passenger car. Room for one", Bit = TeamTrain.UpgradeHidingCrate, Price = 6 },
        new TrainOffer { Name = "Bunting", Blurb = "Party flags on the locomotive. Pure style", Bit = TeamTrain.UpgradeBunting, Price = 1 },
        new TrainOffer { Name = "Rubber duck", Blurb = "A giant duck on the locomotive roof", Bit = TeamTrain.UpgradeDuck, Price = 1 },
        new TrainOffer { Name = "Brighter head lamp", Blurb = "Everyone's head lamp shines stronger and farther", Bit = TeamTrain.UpgradeLamp, Price = 5 },
        new TrainOffer { Name = "Longer cargo bed", Blurb = "More room for loot. Built from the next level", Bit = TeamTrain.UpgradeBayMedium, Price = 6 },
        new TrainOffer { Name = "Full-size cargo bed", Blurb = "The biggest bed. Needs the longer one first", Bit = TeamTrain.UpgradeBayLarge, Price = 10 },
        new TrainOffer { Name = "Potted plant", Blurb = "Makes the passenger car feel like home", Bit = TeamTrain.UpgradePlant, Price = 1 }
    };

    private readonly NetworkVariable<int> trainUpgrades = new NetworkVariable<int>(0);
    public int TrainUpgrades => trainUpgrades.Value;

    private readonly NetworkVariable<int> credits = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> freeUpgrades = new NetworkVariable<int>(0);
    private readonly NetworkVariable<bool> infinite = new NetworkVariable<bool>(false);
    public bool Infinite => infinite.Value;

    public static ShopNet Instance { get; private set; }
    public int Credits => credits.Value;
    public int FreeUpgrades => freeUpgrades.Value;

    private void Awake()
    {
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
        {
            credits.Value = PlayerPrefs.GetInt(CreditsKey, 0);
            freeUpgrades.Value = PlayerPrefs.GetInt(TokensKey, 0);
            trainUpgrades.Value = PlayerPrefs.GetInt(TrainKey, 0);
            locoParts.Value = Mathf.Clamp(PlayerPrefs.GetInt(LocoPartsKey, 0), 0, TeamTrain.LocoPartsNeeded);
            NetworkManager.OnClientConnectedCallback += OnClientConnected;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        ApplySavedUpgrades();
    }

    private void Update()
    {
        if (IsServer && IsSpawned && infinite.Value != DevSettings.InfiniteCredits)
        {
            infinite.Value = DevSettings.InfiniteCredits;
        }

        if (IsServer && IsSpawned && Time.frameCount % 120 == 0)
        {
            ApplySavedUpgrades();
        }
    }

    private static int SlotOf(PlayerGear gear)
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null)
        {
            return 0;
        }

        int index = 0;
        foreach (ulong id in manager.ConnectedClientsIds)
        {
            if (id == gear.OwnerClientId)
            {
                return Mathf.Min(index, 5);
            }

            index++;
        }

        return 0;
    }

    private void ApplySavedUpgrades()
    {
        foreach (PlayerHealth player in PlayerHealth.All)
        {
            PlayerGear gear = player != null ? player.GetComponent<PlayerGear>() : null;
            if (gear == null || !gear.IsSpawned)
            {
                continue;
            }

            int slot = SlotOf(gear);
            int legs = PlayerPrefs.GetInt("Shop_Legs_" + slot, 0);
            int arms = PlayerPrefs.GetInt("Shop_Arms_" + slot, 0);
            if (gear.LegsLevel != legs || gear.ArmsLevel != arms)
            {
                gear.ServerSetUpgrades(legs, arms);
            }
        }
    }

    public void ServerRunEnded(bool completed, int score, int runsCompleted)
    {
        if (!IsServer)
        {
            return;
        }

        int earned = completed ? Mathf.Max(1, score) : Mathf.Max(0, score / 2);
        credits.Value += earned;
        if (completed && runsCompleted > 0 && runsCompleted % RunsPerFreeUpgrade == 0)
        {
            freeUpgrades.Value += 1;
        }

        Save();
    }

    private void Save()
    {
        PlayerPrefs.SetInt(CreditsKey, credits.Value);
        PlayerPrefs.SetInt(TokensKey, freeUpgrades.Value);
        PlayerPrefs.SetInt(TrainKey, trainUpgrades.Value);
        PlayerPrefs.SetInt(LocoPartsKey, locoParts.Value);
        PlayerPrefs.Save();
    }

    public static int UpgradePrice(int level)
    {
        return level >= 0 && level < UpgradePrices.Length ? UpgradePrices[level] : -1;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void BuyItemRpc(int index, RpcParams rpcParams = default)
    {
        PlayerCarry carry = ItemNet.CarryOf(rpcParams.Receive.SenderClientId);
        if (carry == null || index < 0 || index >= Items.Length || ItemNet.Instance == null)
        {
            return;
        }

        Offer offer = Items[index];
        if (!infinite.Value && credits.Value < offer.Price)
        {
            ResultRpc("Not enough credits", RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
            return;
        }

        if (!infinite.Value)
        {
            credits.Value -= offer.Price;
        }

        Save();
        ItemNet.Instance.ServerSpawnGear(offer.Kind, carry, carry.transform.position + carry.transform.forward + Vector3.up);
        ResultRpc("Bought " + offer.Name + "!", RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void BuyUpgradeRpc(bool legs, RpcParams rpcParams = default)
    {
        PlayerCarry carry = ItemNet.CarryOf(rpcParams.Receive.SenderClientId);
        PlayerGear gear = carry != null ? carry.GetComponent<PlayerGear>() : null;
        RpcParams reply = RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp);
        if (gear == null)
        {
            return;
        }

        int level = legs ? gear.LegsLevel : gear.ArmsLevel;
        int price = UpgradePrice(level);
        if (price < 0)
        {
            ResultRpc("Already maxed out", reply);
            return;
        }

        bool free = freeUpgrades.Value > 0 && !infinite.Value;
        if (!free && !infinite.Value && credits.Value < price)
        {
            ResultRpc("Not enough credits", reply);
            return;
        }

        if (free)
        {
            freeUpgrades.Value -= 1;
        }
        else if (!infinite.Value)
        {
            credits.Value -= price;
        }

        int slot = SlotOf(gear);
        PlayerPrefs.SetInt((legs ? "Shop_Legs_" : "Shop_Arms_") + slot, level + 1);
        Save();
        gear.ServerSetUpgrades(legs ? level + 1 : gear.LegsLevel, legs ? gear.ArmsLevel : level + 1);
        ResultRpc((legs ? "Legs" : "Arms") + " upgraded to level " + (level + 1) + (free ? " (free!)" : string.Empty), reply);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void BuyTrainUpgradeRpc(int index, RpcParams rpcParams = default)
    {
        RpcParams reply = RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp);
        if (index < 0 || index >= TrainOffers.Length)
        {
            return;
        }

        TrainOffer offer = TrainOffers[index];
        if ((trainUpgrades.Value & offer.Bit) != 0)
        {
            ResultRpc("The train already has that", reply);
            return;
        }

        if (offer.Bit == TeamTrain.UpgradeBayLarge && (trainUpgrades.Value & TeamTrain.UpgradeBayMedium) == 0)
        {
            ResultRpc("Buy the longer cargo bed first", reply);
            return;
        }

        if (!infinite.Value && credits.Value < offer.Price)
        {
            ResultRpc("Not enough credits", reply);
            return;
        }

        if (!infinite.Value)
        {
            credits.Value -= offer.Price;
        }

        trainUpgrades.Value |= offer.Bit;
        Save();
        ResultRpc("Train upgrade: " + offer.Name + "!", reply);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void ResultRpc(string message, RpcParams rpcParams)
    {
        ShipShop.ShowResult(message);
        SynthSounds.Play2D("coin", 0.5f);
    }
}
