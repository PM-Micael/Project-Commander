using ProjectCommander.Content.Buffs;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Weapons
{
	public class WarHorn : CommanderWeapon
	{
		private const int Duration = 5 * 60;
		private const int Cooldown = 20 * 60;

		public override void AddRecipes() =>
			CreateRecipe().AddIngredient(ItemID.Wood, 12).AddTile(TileID.WorkBenches).Register();

		public override bool CanUseItem(Player player) => player.altFunctionUse != 2 || !player.HasBuff<HornWinded>();

		protected override void Secondary(Player player) {
			player.AddBuff(ModContent.BuffType<BattleCry>(), Duration);
			player.AddBuff(ModContent.BuffType<HornWinded>(), Cooldown);
			SoundEngine.PlaySound(SoundID.Roar with { Pitch = 0.4f, Volume = 0.6f }, player.Center);
		}
	}
}
