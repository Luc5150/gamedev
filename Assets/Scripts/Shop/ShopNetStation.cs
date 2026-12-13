using Unity.Netcode;
using UnityEngine;

public partial class ShopNet
{
    public struct StationOffer
    {
        public string Name;
        public string Blurb;
        public ItemKind Kind;
        public int Price;
        public bool Repair;
        public bool Lamp;
    }

    public static readonly StationOffer[] StationOffers =
    {
        new StationOffer { Name = "Flare", Blurb = "Very bright. Very noticeable", Kind = ItemKind.Flare, Price = 10 },
        new StationOffer { Name = "Noise decoy", Blurb = "It beeps for a while", Kind = ItemKind.Decoy, Price = 15 },
        new StationOffer { Name = "Dynamite", Blurb = "Short fuse. Changes the scenery", Kind = ItemKind.Dynamite, Price = 18 },
        new StationOffer { Name = "Laser pointer", Blurb = "A small red dot", Kind = ItemKind.LaserPointer, Price = 15 },
        new StationOffer { Name = "Megaphone", Blurb = "HONK. Makes you louder", Kind = ItemKind.Megaphone, Price = 20 },
        new StationOffer { Name = "Knockback gun", Blurb = "Shoves whatever you aim at", Kind = ItemKind.KnockbackGun, Price = 25 },
        new StationOffer { Name = "BIG HAMMER", Blurb = "BONK. Heavy, loud, built for one job", Kind = ItemKind.BigHammer, Price = 120 },
        new StationOffer { Name = "Brighter head lamp", Blurb = "Everyone's head lamp shines stronger, for good", Lamp = true, Price = 40 },
        new StationOffer { Name = "Mech repair", Blurb = "Bolts your broken arms and legs back on", Repair = true, Price = 30 }
    };

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void BuyStationRpc(int index, RpcParams rpcParams = default)
    {
        RpcParams reply = RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp);
        PlayerCarry carry = ItemNet.CarryOf(rpcParams.Receive.SenderClientId);
        TeamTrain train = TeamTrain.Current;
        if (carry == null || index < 0 || index >= StationOffers.Length || train == null || !train.StationOpen || MissionState.Instance == null)
        {
            return;
        }

        StationOffer offer = StationOffers[index];
        if (offer.Lamp && (trainUpgrades.Value & TeamTrain.UpgradeLamp) != 0)
        {
            StationResultRpc("You already have the brighter lamp", reply);
            return;
        }

        if (!infinite.Value && !MissionState.Instance.SpendScore(offer.Price))
        {
            StationResultRpc("Not enough cargo money (" + MissionState.Instance.Score + ")", reply);
            return;
        }

        if (offer.Lamp)
        {
            trainUpgrades.Value |= TeamTrain.UpgradeLamp;
            Save();
            StationResultRpc("Brighter head lamps for everyone!", reply);
            return;
        }

        if (offer.Repair)
        {
            MechBody mech = carry.GetComponent<MechBody>();
            if (mech != null)
            {
                mech.ServerRepair();
            }

            StationResultRpc("Mech repaired!", reply);
            return;
        }

        if (ItemNet.Instance != null)
        {
            ItemNet.Instance.ServerSpawnGear(offer.Kind, carry, carry.transform.position + carry.transform.forward + Vector3.up);
        }

        StationResultRpc("Bought " + offer.Name + "!", reply);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void StationResultRpc(string message, RpcParams rpcParams)
    {
        StationShop.ShowResult(message);
        SynthSounds.Play2D("coin", 0.5f);
    }
}
