using ProjectCommander.Content.Buffs;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Accessories
{
	// The lowest rank there is: command before there is a uniform to be had
	public class CommanderBadge : ModItem
	{
		public const string Ores = "ProjectCommander:CopperOrTinOre";

		public override void SetDefaults() {
			Item.width = 28;
			Item.height = 28;
			Item.accessory = true;
			Item.rare = ItemRarityID.White;
			Item.value = Item.buyPrice(silver: 2);
		}

		public override void UpdateAccessory(Player player, bool hideVisual) =>
			player.AddBuff(ModContent.BuffType<InCommand>(), 2);

		public override void AddRecipes() =>
			CreateRecipe().AddRecipeGroup(Ores, 8).AddIngredient(ItemID.Wood, 5).AddTile(TileID.WorkBenches).Register();
	}

	// Each world has copper or tin, so the badge takes either
	public class BadgeOres : ModSystem
	{
		public override void AddRecipeGroups() =>
			RecipeGroup.RegisterGroup(CommanderBadge.Ores, new RecipeGroup(() => "Copper or Tin Ore", ItemID.CopperOre, ItemID.TinOre));
	}
}
