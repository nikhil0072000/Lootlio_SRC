using System.Collections.Generic;
using Lootlio;
using Lootlio.EditorTools;
using Lootlio.Payments;
using Lootlio.Shop;
using NUnit.Framework;
using Playlio.Auth;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The prefab-based screens: they exist, every Inspector slot is filled and the shop rows sell the right booster.</summary>
public sealed class EditableUiTests
{
    private static void AssertSlotsFilled(Component component)
    {
        SerializedProperty slot = new SerializedObject(component).GetIterator();
        bool enterChildren = true;
        while (slot.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (slot.propertyType == SerializedPropertyType.ObjectReference)
                Assert.IsNotNull(slot.objectReferenceValue, component.GetType().Name + "." + slot.name + " is empty");
        }
    }

    private static void AssertNoMissingScripts(GameObject root)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject), child.name);
    }

    [Test, Category("GameLogic")]
    public void SignInCheckoutAndLobby_LoadFromResources_WithEverySlotFilled()
    {
        Component[] screens =
        {
            Resources.Load<PlaylioAuthScreen>(PlaylioAuthScreen.PrefabPath),
            Resources.Load<PaymentScreen>(PaymentScreen.PrefabPath),
            Resources.Load<LootlioLobbyButtons>(LootlioLobbyButtons.PrefabPath)
        };
        foreach (Component screen in screens)
        {
            Assert.IsNotNull(screen, "a prefab is missing in Assets/Resources/UI");
            AssertSlotsFilled(screen);
            AssertNoMissingScripts(screen.gameObject);
        }
    }

    [Test, Category("GameLogic")]
    public void LobbyTabs_CanBeMovedByHand()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EditableUiBuilder.LobbyPath);
        Assert.IsNotNull(prefab);
        Assert.IsEmpty(prefab.GetComponentsInChildren<LayoutGroup>(true), "a layout group would push the tabs back");
        Assert.AreEqual(3, prefab.GetComponentsInChildren<Button>(true).Length);
    }

    [Test, Category("GameLogic")]
    public void ShopPopup_HasOneRowPerBooster_AndEachBuyButtonSellsItsOwnRow()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EditableUiBuilder.ShopPath);
        SerializedProperty rows = new SerializedObject(prefab.GetComponent<PopupShopCoin>()).FindProperty("boosterRows");
        Assert.AreEqual(5, rows.arraySize);

        var types = new HashSet<Booster.BoosterType>();
        for (int i = 0; i < rows.arraySize; i++)
        {
            var row = (BoosterShopRow)rows.GetArrayElementAtIndex(i).objectReferenceValue;
            Assert.IsNotNull(row);
            AssertSlotsFilled(row);
            Assert.IsTrue(types.Add(row.BoosterType), row.BoosterType + " is listed twice");

            var button = (Button)new SerializedObject(row).FindProperty("buyButton").objectReferenceValue;
            SerializedProperty calls = new SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            Assert.AreEqual(1, calls.arraySize);
            SerializedProperty call = calls.GetArrayElementAtIndex(0);
            Assert.AreEqual("MakeBuyProduct", call.FindPropertyRelative("m_MethodName").stringValue);
            Assert.AreEqual(i, call.FindPropertyRelative("m_Arguments.m_IntArgument").intValue);
        }
    }

    [Test, Category("ReCheck")]
    public void ReCheck_OnlyTheGamesOwnShopIsLeft()
    {
        Assert.IsNull(typeof(BoosterShopRow).Assembly.GetType("Lootlio.Shop.ShopScreen"), "the separate code-built shop still exists");
        string list = System.IO.File.ReadAllText("Assets/Prefab/PopupList.prefab");
        StringAssert.Contains(AssetDatabase.AssetPathToGUID(EditableUiBuilder.ShopPath), list, "PopupList no longer opens the shop popup");
        AssertNoMissingScripts(AssetDatabase.LoadAssetAtPath<GameObject>(EditableUiBuilder.ShopPath));
    }

    [Test, Category("Regression")]
    public void BuildingAgain_KeepsHandEdits()
    {
        // Without this the test itself would do the setup that is still missing.
        Assert.AreEqual(5, AssetDatabase.LoadAssetAtPath<GameObject>(EditableUiBuilder.ShopPath).GetComponentsInChildren<BoosterShopRow>(true).Length,
            "run Tools > Lootlio > Create Editable UI Prefabs first");

        string[] paths = { EditableUiBuilder.SignInPath, EditableUiBuilder.CheckoutPath, EditableUiBuilder.LobbyPath, EditableUiBuilder.ShopPath };
        var before = new List<string>();
        foreach (string path in paths)
            before.Add(System.IO.File.ReadAllText(path));

        EditableUiBuilder.Build();

        for (int i = 0; i < paths.Length; i++)
            Assert.AreEqual(before[i], System.IO.File.ReadAllText(paths[i]), paths[i] + " was changed");
    }
}
