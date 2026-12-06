using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using TBARX.Common;

namespace TBARX.Items;

public class StandArrow : ModItem
{
	public override void SetDefaults()
	{
		Item.width = Item.height = 30;
		Item.value = Item.sellPrice(0, 20, 0, 0);
		Item.useStyle = ItemUseStyleID.Swing;
		Item.useAnimation = Item.useTime = 20;
		Item.rare = ItemRarityID.Purple;
		Item.noUseGraphic = true;
	}

	public override bool? UseItem(Player player)
	{
		if (player.whoAmI == Main.myPlayer) ArrowSelect.OpenScreen();
		return true;
	}

	public override void AddRecipes()
	{
		CreateRecipe().AddIngredient(ItemID.Meteorite, 5).AddIngredient(ItemID.Wood, 20).AddIngredient(ItemID.Feather, 2).AddTile(TileID.Anvils).Register();
	}
}
