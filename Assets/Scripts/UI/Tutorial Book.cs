using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The "How to Play" booklet on the title and pause menus: one topic per page, flipped with Previous / Next (or the arrow keys, A and D).
/// It is only text. Edit the pages in Pages() below. GameMenu creates it and closes it with [Esc].
/// </summary>
public class TutorialBook : MonoBehaviour
{
    struct Page
    {
        public string title, body;
        public Page(string t, string b) { title = t; body = b; }
    }

    static List<Page> Pages() => new List<Page>
    {
        new Page("THE GOAL",
            "You are a spearfisher, and your boat is home.\n\n" +
            "<color=#ffd75e>Dive  >  Hunt  >  Collect  >  Return to the boat  >  Sell  >  Upgrade</color>\n\n" +
            "Swim down from the boat, hunt fish, bring them back and sell them at the marketplace. " +
            "With the money buy better gear, weapons and bigger boats, so you can dive longer, go deeper and take on the biggest, most dangerous fish in the ocean.\n\n" +
            "The game shows almost nothing on screen on purpose. The only thing always visible is the blue air bar down the left side. " +
            "Money and prices are shown only at the marketplace."),

        new Page("SWIMMING AND AIR",
            "<color=#ffd75e>W A S D</color> swim (you swim where you look, up and down too).  <color=#ffd75e>Space</color> swims up, <color=#ffd75e>Ctrl</color> swims down, <color=#ffd75e>Shift</color> sprints, holding <color=#ffd75e>Alt</color> lets you look around while you keep drifting.\n\n" +
            "Your air is the blue bar on the left. It drains while your head is underwater, faster when you sprint or swim hard, and refills at the surface.\n\n" +
            "When it runs out you start taking damage. When your health runs out you black out.\n\n" +
            "Careful: when you are hurt (below about 80% health) your air drains faster, and the screen turns grey and red when you take damage."),

        new Page("THE BOAT",
            "You start on your boat. To get back on after a dive, swim to the hull at the surface and press <color=#ffd75e>E</color> to climb aboard.\n\n" +
            "On deck:\n" +
            "<color=#ffd75e>Steering wheel</color> (or the engine on the wooden boats): stand close and press E to open the Marketplace.\n" +
            "<color=#ffd75e>Cooler</color> (Scout, Speed and Fishing boats): stand close and press E to keep fish fresh, or cook them.\n" +
            "<color=#ffd75e>P</color> while swimming calls your boat to you (Scout, Speed and Fishing boats). It drives slowly and burns gas.\n\n" +
            "Bigger boats carry more, go farther and have room for big fish."),

        new Page("WEAPONS",
            "Switch weapons with <color=#ffd75e>1 2 3 4</color> or the mouse wheel.\n\n" +
            "<color=#ffd75e>1  Hands</color>: punch and grab small fish.\n" +
            "<color=#ffd75e>2  Knife</color>: quick slices up close.\n" +
            "<color=#ffd75e>3  Spear</color>: hold both mouse buttons to charge and throw it. Jab with the right button.\n" +
            "<color=#ffd75e>4  Speargun</color>: aim with the right mouse button, shoot with the left. Shots spread less if you stay still.\n\n" +
            "Better weapons and ammo are bought at the marketplace. Hits on the head and body hurt more than hits on the tail."),

        new Page("HUNTING",
            "Fish swim in schools or alone, and they flee when startled. Some live on the bottom, in kelp forests, in seagrass meadows, on reefs or out in open water. Learn where each one lives.\n\n" +
            "<color=#ffd75e>Speargun:</color> darts and line harpoons stick in the fish. <color=#ffd75e>R</color> reloads; hold R with a line out to reel the fish in. <color=#ffd75e>Q</color> switches ammo. A struggling fish can snap a weak line.\n\n" +
            "A fish you kill messily is worth less than a clean kill. Darts you do not recover can be bought again, and heavier shots fly less far.\n\n" +
            "Wounded fish bleed, and blood draws predators. Be ready for company."),

        new Page("CARRYING FISH",
            "Small and medium fish go on your belt. The belt has a limited number of slots, and everything you carry weighs you down: you swim slower, and rising with a heavy load is much slower. Dive weights help you sink. Press <color=#ffd75e>G</color> to drop them in an emergency.\n\n" +
            "<color=#ffd75e>Tab</color> shows your belt, weight and air. The list shows only species. Prices are shown only at the marketplace.\n" +
            "<color=#ffd75e>X</color> drops a fish from the belt. <color=#ffd75e>F</color> eats a fish.\n\n" +
            "Fish spoil: they are worth less the longer they sit. Fish kept in the boat's cooler spoil much slower."),

        new Page("BIG FISH AND TOWING",
            "Manta rays, sunfish, tuna, swordfish and sharks are too big for your belt.\n\n" +
            "1. Kill it. It stays in the water.\n" +
            "2. Swim next to it and press <color=#ffd75e>T</color> to tie it on and tow it behind you.\n" +
            "3. You cannot sprint while towing. Swim it back to your boat at normal speed.\n" +
            "4. Climb aboard and press <color=#ffd75e>T</color> again to haul it into the boat's big fish storage.\n\n" +
            "Speed boats hold 1 big fish, Scout boats 2 and Fishing boats 5. Big fish sell for a lot and give a lot of experience. A dead fish in the water can attract predators too."),

        new Page("THE MARKETPLACE",
            "Press E at the wheel. The game freezes while it is open.\n\n" +
            "<color=#ffd75e>Sell Fish</color>: sell one fish or everything. A bigger boat with a motor can sell fast (expedited sale) for a bonus.\n" +
            "<color=#ffd75e>Equipment</color>: goggles, masks, head lamp, wetsuits, fins, weights, air tanks, cooling, kitchen gear, weapons, ammo, belts, boats, gas and your boat's ping. Your stats are on the right.\n" +
            "<color=#ffd75e>Skills</color>: spend skill tokens.\n\n" +
            "You can switch back to any boat you already own."),

        new Page("EXPERIENCE AND SKILLS",
            "Eating a fish (<color=#ffd75e>F</color>) heals you and gives experience. Bigger fish give more. A fish cooked in the cooler gives extra, and kitchen gear adds more. Landing a big fish gives a large bonus.\n\n" +
            "Every level gives a skill token (maximum level 100). Spend tokens in the Skills tab of the marketplace: health, regeneration, air, swim and sprint speed, damage, reel strength, line length, sell value and more. Some skills unlock others.\n\n" +
            "Fish you eat are fish you do not sell, so choose."),

        new Page("DANGERS",
            "<color=#ffd75e>Bluefin tuna</color> are very fast and ram you if you swim into their path.\n" +
            "<color=#ffd75e>Swordfish</color> patrol the middle of the water, follow schools of trout and salmon, and slash with their swords if you hunt near them. They follow a diver carrying a tuna.\n" +
            "<color=#ffd75e>Hammerhead sharks</color> live in kelp forests and reefs. They are calm until a fish bleeds, then they come for the fish and maybe you.\n" +
            "<color=#ffd75e>Great white sharks</color> are rare and roam everywhere. Hunting manta rays, sunfish or tuna can draw one to you. They are very hard to kill.\n\n" +
            "If a big predator comes, get out. Hurting one only makes it angrier."),

        new Page("NIGHT AND VISIBILITY",
            "The day cycles into night, and it is much harder to see underwater at night and the deeper you go.\n\n" +
            "<color=#ffd75e>Goggles and masks</color> let you see farther. A <color=#ffd75e>head lamp</color> wins back half of what the night takes away. The Sharp Eyes skill helps too.\n\n" +
            "Plan your dive: how much air you have, how far you are from the boat and how heavy you are all decide whether you make it back."),

        new Page("IF YOU DIE",
            "If your health runs out, whether from drowning or from a fish, you wake up on your boat.\n\n" +
            "<color=#ff8a80>You lose everything you carried:</color> the fish on your belt, your gear, your weapons and your belt upgrades. Money you already earned and what is stored on the boat is safe.\n\n" +
            "A message tells you what injured you. Drowning is a blackout.\n\n" +
            "So do not carry more than you can afford to lose, and come back up before you run out of air."),

        new Page("CONTROLS",
            "<color=#ffd75e>W A S D</color> swim   <color=#ffd75e>Space</color> up   <color=#ffd75e>Ctrl</color> down   <color=#ffd75e>Shift</color> sprint   <color=#ffd75e>Alt</color> free look\n" +
            "<color=#ffd75e>1 2 3 4</color> / wheel: weapons   <color=#ffd75e>Left click</color> attack   <color=#ffd75e>Right click</color> jab, grab, aim\n" +
            "<color=#ffd75e>Both buttons</color> throw the spear   <color=#ffd75e>R</color> reload / reel   <color=#ffd75e>Q</color> switch ammo\n" +
            "<color=#ffd75e>Tab</color> belt   <color=#ffd75e>X</color> drop fish   <color=#ffd75e>F</color> eat   <color=#ffd75e>G</color> drop weights\n" +
            "<color=#ffd75e>E</color> climb aboard, marketplace, cooler   <color=#ffd75e>T</color> tow / haul a big fish   <color=#ffd75e>P</color> call the boat\n" +
            "<color=#ffd75e>Esc</color> pause\n\n" +
            "Good luck, and watch your air."),
    };

    List<Page> pages;
    int index;
    Text titleText, bodyText, counterText;
    Button prevButton, nextButton;
    Action onClose;

    public static GameObject Create(Transform root, Action onClose)
    {
        var panel = MenuUI.Fill(MenuUI.Rect(root, "Tutorial"));
        MenuUI.Fill(MenuUI.Image(panel, "Dim", MenuUI.Dim).rectTransform);
        var book = MenuUI.Image(panel, "Book", MenuUI.Panel);
        MenuUI.Centre(book.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1400f, 860f));
        var spine = MenuUI.Image(book.transform, "Spine", new Color(1f, 0.85f, 0.35f, 0.25f));
        MenuUI.Place(spine.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(10f, 0f));

        var tb = panel.gameObject.AddComponent<TutorialBook>();
        tb.onClose = onClose;
        tb.pages = Pages();

        var heading = MenuUI.Text(book.transform, "HOW TO PLAY", 26, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.55f), FontStyle.Bold);
        MenuUI.Place(heading.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(60f, -64f), new Vector2(-60f, -24f));
        tb.titleText = MenuUI.Text(book.transform, "", 58, TextAnchor.MiddleLeft, MenuUI.Gold, FontStyle.Bold);
        MenuUI.Place(tb.titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(60f, -150f), new Vector2(-60f, -70f));
        tb.bodyText = MenuUI.Text(book.transform, "", 30, TextAnchor.UpperLeft, Color.white);
        tb.bodyText.supportRichText = true;
        tb.bodyText.lineSpacing = 1.1f;
        MenuUI.Place(tb.bodyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(60f, 120f), new Vector2(-60f, -170f));

        tb.counterText = MenuUI.Text(book.transform, "", 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
        MenuUI.Place(tb.counterText.rectTransform, new Vector2(0.4f, 0f), new Vector2(0.6f, 0f), new Vector2(0f, 30f), new Vector2(0f, 90f));
        tb.prevButton = MenuUI.Button(book.transform, "< Previous", 28, tb.Prev);
        MenuUI.Place((RectTransform)tb.prevButton.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 30f), new Vector2(330f, 90f));
        tb.nextButton = MenuUI.Button(book.transform, "Next >", 28, tb.Next);
        MenuUI.Place((RectTransform)tb.nextButton.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-330f, 30f), new Vector2(-60f, 90f));
        var close = MenuUI.Button(book.transform, "Close", 24, () => onClose?.Invoke());
        MenuUI.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-200f, -76f), new Vector2(-40f, -26f));

        tb.Show(0);
        panel.gameObject.SetActive(false);
        return panel.gameObject;
    }

    void OnEnable() { if (pages != null) Show(0); }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Next();
        if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Prev();
    }

    void Next() { Show(index + 1); }
    void Prev() { Show(index - 1); }

    void Show(int i)
    {
        index = Mathf.Clamp(i, 0, pages.Count - 1);
        titleText.text = pages[index].title;
        bodyText.text = pages[index].body;
        counterText.text = "Page " + (index + 1) + " of " + pages.Count;
        prevButton.interactable = index > 0;
        nextButton.interactable = index < pages.Count - 1;
    }
}
