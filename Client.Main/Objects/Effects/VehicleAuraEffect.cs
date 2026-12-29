#nullable enable
using System;
using System.Threading.Tasks;
using Client.Main.Content;
using Client.Main.Controllers;
using Client.Main.Objects.Effects.Particles;
using Client.Main.Objects.Vehicle;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Objects.Effects
{
    /// <summary>
    /// Glowing embers around a mount, in the colour of its kind: they rise from the body, and fly up from the
    /// ground while it runs. The Fenrirs glow strongest.
    /// </summary>
    public sealed class VehicleAuraEffect : SourceParticleSystem
    {
        private const string LightTexturePath = "Effect/flare01.jpg";
        private const int MaxParticles = 72;
        private const float RunningFactor = 1.8f;

        private readonly VehicleObject _vehicle;
        private Texture2D _texture = null!;
        private Vector2 _textureCenter;
        private float _emission;

        /// <summary>True while the mount is running; the vehicle toggles this.</summary>
        public bool Running { get; set; }

        protected override Texture2D? ParticleTexture => _texture;
        protected override Vector2 ParticleTextureCenter => _textureCenter;

        public VehicleAuraEffect(VehicleObject vehicle)
            : base(MaxParticles)
        {
            _vehicle = vehicle ?? throw new ArgumentNullException(nameof(vehicle));
            BlendState = BlendState.Additive;
            MaxDistance = 2200f;
            ReferenceDistance = 350f;
            ScaleGrowth = 0f;
        }

        public override async Task LoadContent()
        {
            await TextureLoader.Instance.Prepare(LightTexturePath);
            _texture = await TextureLoader.Instance.PrepareAndGetTexture(LightTexturePath) ?? GraphicsManager.Instance.Pixel;
            _textureCenter = new Vector2(_texture.Width * 0.5f, _texture.Height * 0.5f);
        }

        /// <summary>Colour and embers per second of a mount (indices of VehicleDatabase); no embers for other mounts.</summary>
        private static (Vector3 Color, float Rate) GetStyle(int vehicle) => vehicle switch
        {
            11 or 15 => (new Vector3(0.62f, 0.42f, 1.00f), 34f), // black Fenrir
            12 or 16 => (new Vector3(0.25f, 0.60f, 1.00f), 34f), // blue Fenrir
            13 or 17 => (new Vector3(1.00f, 0.72f, 0.22f), 40f), // gold Fenrir
            14 or 18 => (new Vector3(1.00f, 0.30f, 0.12f), 28f), // red Fenrir
            0 => (new Vector3(0.50f, 0.38f, 0.95f), 22f),        // Dark Horse
            8 => (new Vector3(0.45f, 0.80f, 1.00f), 20f),        // Dinorant
            7 => (new Vector3(1.00f, 0.88f, 0.60f), 14f),        // Uniria
            _ => (Vector3.Zero, 0f),
        };

        protected override void OnBeforeParticlesUpdated(float dt)
        {
            if (_texture == null || _vehicle.Hidden || !_vehicle.Visible || _vehicle.Model == null)
            {
                _emission = 0f;
                return;
            }

            var (color, rate) = GetStyle(_vehicle.ItemIndex);
            if (rate <= 0f)
                return;

            _emission += rate * (Running ? RunningFactor : 1f) * MathF.Min(dt, 0.1f);
            Matrix[] bones = _vehicle.GetBoneTransforms();
            if (bones == null || bones.Length == 0)
                return;

            Matrix world = _vehicle.WorldPosition;
            float ground = World?.Terrain != null
                ? World.Terrain.RequestTerrainHeight(world.Translation.X, world.Translation.Y)
                : world.Translation.Z;

            for (; _emission >= 1f; _emission -= 1f)
            {
                Vector3 position = Vector3.Transform(bones[MuGame.Random.Next(bones.Length)].Translation, world);
                bool fromGround = Running && MuGame.Random.Next(2) == 0;
                if (fromGround)
                    position.Z = ground + 6f;
                position += new Vector3(RandomRange(-9f, 9f), RandomRange(-9f, 9f), RandomRange(-4f, 8f));
                CreateParticle(fromGround ? 1 : 0, position, Vector3.Zero, color);
            }
        }

        protected override void OnParticleCreated(ref SourceParticle particle)
        {
            bool fromGround = particle.Type == 1;
            particle.MaxLifeTime = particle.LifeTime = RandomRange(0.45f, fromGround ? 0.75f : 1.0f);
            particle.Scale = RandomRange(0.16f, fromGround ? 0.5f : 0.36f);
            particle.Velocity = new Vector3(
                RandomRange(-14f, 14f),
                RandomRange(-14f, 14f),
                RandomRange(18f, fromGround ? 80f : 52f));
        }

        protected override float GetParticleScale(in SourceParticle particle, float lifeRatio, float distanceScale, float perspectiveScale) =>
            particle.Scale * (0.45f + 0.55f * lifeRatio) * distanceScale * perspectiveScale;

        protected override Color GetParticleColor(in SourceParticle particle, float lifeRatio)
        {
            // Quick fade in, slow fade out.
            float fade = MathF.Min(1f, (1f - lifeRatio) * 6f) * MathF.Min(1f, lifeRatio * 1.6f);
            return new Color(particle.Light.X, particle.Light.Y, particle.Light.Z, 0.7f * fade);
        }
    }
}
