using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace ProjectCommander.Common
{
	// The player's swing of a tool or block, reproduced for allies.
	public static class Swing
	{
		public const int Duration = 15;

		// Where the item is held, for a player-sized body whose top-left corner is at position.
		public static (Vector2 location, float rotation) Pose(Vector2 position, int direction, Item item, int remaining) {
			Main.instance.LoadItem(item.type);
			float halfWidth = TextureAssets.Item[item.type].Width() * 0.5f;
			float progress = remaining / (float)Duration;
			float centerX = position.X + 10f;

			Vector2 location;
			if (progress < 0.333f)
				location = new Vector2(centerX + (halfWidth - 10f) * direction, position.Y + 24f);
			else if (progress < 0.666f)
				location = new Vector2(centerX + (halfWidth - 10f) * direction, position.Y + 10f);
			else
				location = new Vector2(centerX - (halfWidth - 6f) * direction, position.Y + 10f);

			return (location, (progress - 0.5f) * -direction * 3.5f - direction * 0.3f);
		}

		// Draws just the item, over an ally who is wearing their own sprite.
		public static void Draw(SpriteBatch spriteBatch, NPC npc, Item item, int remaining, Vector2 screenPos, Color light) {
			var position = new Vector2(npc.Center.X - 10f, npc.Bottom.Y - 42f + npc.gfxOffY);
			int direction = npc.spriteDirection == 0 ? 1 : npc.spriteDirection;
			(Vector2 location, float rotation) = Pose(position, direction, item, remaining);

			Texture2D texture = TextureAssets.Item[item.type].Value;
			var handle = new Vector2(direction == 1 ? 0 : texture.Width, texture.Height);
			spriteBatch.Draw(texture, location - screenPos, null, light, rotation, handle, item.scale,
				direction == 1 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
		}
	}
}
