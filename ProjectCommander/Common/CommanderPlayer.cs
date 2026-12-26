using Terraria.ModLoader;

namespace ProjectCommander.Common
{
	public class CommanderPlayer : ModPlayer
	{
		// How many can follow. Accessories and armour add to it from their own update hooks.
		public int PartySlots = 1;

		// Spent on orders and earned back by the party (see Valor). Full on entering a world.
		private const int BaseValor = 10;
		public int MaxValor = BaseValor; // gear adds to it
		public int Valor = BaseValor;
		private bool fill; // top it up once the gear has been counted

		public override void OnEnterWorld() => fill = true;

		public override void PostUpdateEquips() {
			Valor = fill ? MaxValor : System.Math.Min(Valor, MaxValor);
			fill = false;
		}

		// What the uniform adds to every party member
		public float AllyDamage;
		public int AllyDefense;

		public override void ResetEffects() {
			PartySlots = 1;
			MaxValor = BaseValor;
			AllyDamage = 0f;
			AllyDefense = 0;
		}
	}
}
