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
    }

    public static readonly StationOffer[] StationOffers =
    {
        new StationOffer { Name = "Flare", Blurb = "Lights an area and pulls monster attention", Kind = ItemKind.Flare, Price = 10 },
        new StationOffer { Name = "Noise decoy", Blurb = "Beeps for 15 s, monsters go check it", Kind = ItemKind.Decoy, Price = 15 },
        new StationOffer { Name = "Dynamite", Blurb = "Blasts rubble and boulders open, or caves a tunnel shut", Kind = ItemKind.Dynamite, Price = 18 },
        new StationOffer { Name = "Laser pointer", Blurb = "Point at stuff. Monsters stare at the dot", Kind = ItemKind.LaserPointer, Price = 15 },
        new StationOffer { Name = "Megaphone", Blurb = "HONK, and your voice carries further", Kind = ItemKind.Megaphone, Price = 20 },
        new StationOffer { Name = "Knockback gun", Blurb = "Shoves whatever you aim at. Third shot backfires", Kind = ItemKind.KnockbackGun, Price = 25 },
        new StationOffer { Name = "BIG HAMMER", Blurb = "Pancakes teammates with a clang. Useless on monsters (it shatters)", Kind = ItemKind.BigHammer, Price = 120 },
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
        if (!infinite.Value && !MissionState.Instance.SpendScore(offer.Price))
        {
            StationResultRpc("Not enough cargo money (" + MissionState.Instance.Score + ")", reply);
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
