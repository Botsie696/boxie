using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Diamond-only characters (CubeSkin.diamondPrice > 0, the Pals' Thunder and Twinkle): their card and BUY button show a gem
/// and the diamond price, the savings bar fills from the diamond wallet, and the purchase spends diamonds
/// (SaveSystem.TrySpendDiamonds) with the same flight / reveal as coins, gems flying instead. A small gem pill under the coin
/// pill shows the balance whenever the catalog sells anything for diamonds. Diamonds come only from challenges and the daily
/// calendar, so these characters reward coming back.
/// </summary>
public partial class ShopController
{
    TextMeshProUGUI gemText;
    RectTransform gemIcon;
    int lastGems = int.MinValue;

    static bool ForGems(CubeSkin sk) => sk != null && sk.ForDiamonds;
    static int Cost(CubeSkin sk) => ForGems(sk) ? sk.diamondPrice : sk.Price;
    static int Wallet(CubeSkin sk) => ForGems(sk) ? SaveSystem.Diamonds : SaveSystem.Coins;
    static bool CanAfford(CubeSkin sk) => Wallet(sk) >= Cost(sk);
    static Sprite CurrencyIcon(CubeSkin sk) => ForGems(sk) ? CloseCallDiamondUI.SharedGem : MenuIcons.Coin;

    bool AnyGemSkins()
    {
        if (catalog == null) return false;
        foreach (CubeSkin s in catalog.skins) if (ForGems(s)) return true;
        return false;
    }

    /// <summary>Under the coin pill, right-aligned with it.</summary>
    void BuildGemPill(RectTransform safe, float m)
    {
        if (!AnyGemSkins()) return;
        Image pill = MainMenuController.NewImage(safe, "Gems", MenuIcons.Pill, Slate);
        pill.pixelsPerUnitMultiplier = 32f / 46f;
        pill.raycastTarget = false;
        MainMenuController.Place(pill.rectTransform, new Vector2(1f, 1f), new Vector2(-m, -150f), new Vector2(200f, 70f), new Vector2(1f, 1f));
        Image gi = MainMenuController.NewImage(pill.rectTransform, "Icon", CloseCallDiamondUI.SharedGem, Color.white);
        MainMenuController.Place(gi.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(50f, 50f), new Vector2(0f, 0.5f));
        gi.raycastTarget = false;
        gi.preserveAspect = true;
        gemIcon = gi.rectTransform;
        gemText = menu.NewText(pill.rectTransform, "Count", menu.TitleFont, 38f, Color.white, TextAlignmentOptions.Right);
        MainMenuController.Place(gemText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, 2f), new Vector2(120f, 60f), new Vector2(1f, 0.5f));
        gemText.enableAutoSizing = true; gemText.fontSizeMin = 22f; gemText.fontSizeMax = 38f;
        lastGems = int.MinValue;
        TickGems();
    }

    void TickGems()
    {
        if (gemText == null) return;
        int g = SaveSystem.Diamonds;
        if (g == lastGems) return;
        lastGems = g;
        gemText.SetText(Full(g));
    }

    /// <summary>Spends the selected skin's currency; false = not enough.</summary>
    static bool Spend(CubeSkin sk) => ForGems(sk) ? SaveSystem.TrySpendDiamonds(sk.diamondPrice) : SaveSystem.TrySpend(sk.Price);

    /// <summary>Where the purchase flight starts and what flies: the gem pill for diamond characters.</summary>
    Vector2 FlightStart(CubeSkin sk)
    {
        RectTransform from = ForGems(sk) && gemIcon != null ? gemIcon : coinIcon;
        Sprite s = CurrencyIcon(sk);
        for (int i = 0; i < FlightCount; i++)
        {
            var img = flights[i] != null ? flights[i].GetComponent<Image>() : null;
            if (img != null && img.sprite != s) { img.sprite = s; img.preserveAspect = true; }
        }
        return flightLayer.InverseTransformPoint(from.position);
    }
}
