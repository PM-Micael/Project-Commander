using Terraria;
using Terraria.ID;

namespace ProjectCommander.Content.Weapons
{
	// Sold by the Clothier, for the fights leading up to the Wall of Flesh
	public class CommandantStandard : CommandBanner
	{
		public override float AuraDamage => 0.25f;
		public override int AuraDefense => 8;

		public override void SetDefaults() {
			base.SetDefaults();
			Item.rare = ItemRarityID.Orange;
			Item.value = Item.buyPrice(gold: 3);
		}
	}
}
