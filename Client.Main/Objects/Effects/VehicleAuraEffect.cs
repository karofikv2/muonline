#nullable enable
using System;
using System.Threading.Tasks;
using Client.Main.Content;
using Client.Main.Controllers;
using Client.Main.Graphics;
using Client.Main.Objects.Effects.Particles;
using Client.Main.Objects.Vehicle;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Objects.Effects
{
    /// <summary>
    /// A soft glow over a mount's body with embers rising from it, in the colour of its kind; while it runs more
    /// embers fly up from the ground. The Fenrirs glow strongest. Particle scales are sizes in world units.
    /// </summary>
    public sealed class VehicleAuraEffect : SourceParticleSystem
    {
        private const string LightTexturePath = "Effect/flare01.jpg";
        private const int MaxParticles = 110;
        private const float RunningFactor = 1.6f;
        private const float GlowsPerSecond = 9f;
        private const int Ember = 0;
        private const int GroundEmber = 1;
        private const int Glow = 2;

        private readonly VehicleObject _vehicle;
        private Texture2D _texture = null!;
        private Vector2 _textureCenter;
        private float _emission;
        private float _glowEmission;
        private Vector3 _lastBodyPosition;
        private Vector3 _bodyMovement;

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
            MinDistanceScale = 1f;
            DepthTowardCamera = 45f;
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
                _glowEmission = 0f;
                _bodyMovement = Vector3.Zero;
                return;
            }

            // At this distance one world unit covers one pixel of the window, on every screen and zoom.
            float windowHeight = GraphicsManager.Instance.GraphicsDevice.PresentationParameters.BackBufferHeight;
            ReferenceDistance = windowHeight / (2f * MathF.Tan(MathHelper.ToRadians(Camera.Instance.FOV) * 0.5f));

            Vector3 body = _vehicle.WorldPosition.Translation;
            _bodyMovement = body - _lastBodyPosition;
            if (_bodyMovement.LengthSquared() > 200f * 200f)
                _bodyMovement = Vector3.Zero; // just mounted, or moved to another place
            _lastBodyPosition = body;

            var (color, rate) = GetStyle(_vehicle.ItemIndex);
            if (rate <= 0f)
                return;

            _emission += rate * (Running ? RunningFactor : 1f) * MathF.Min(dt, 0.1f);
            _glowEmission += GlowsPerSecond * MathF.Min(dt, 0.1f);
            Matrix[] bones = _vehicle.GetBoneTransforms();
            if (bones == null || bones.Length == 0)
                return;

            Matrix world = _vehicle.WorldPosition;
            float ground = World?.Terrain != null
                ? World.Terrain.RequestTerrainHeight(world.Translation.X, world.Translation.Y)
                : world.Translation.Z;

            for (; _glowEmission >= 1f; _glowEmission -= 1f)
            {
                Vector3 position = Vector3.Transform(bones[MuGame.Random.Next(bones.Length)].Translation, world);
                CreateParticle(Glow, position, Vector3.Zero, color);
            }

            for (; _emission >= 1f; _emission -= 1f)
            {
                Vector3 position = Vector3.Transform(bones[MuGame.Random.Next(bones.Length)].Translation, world);
                bool fromGround = Running && MuGame.Random.Next(2) == 0;
                if (fromGround)
                    position.Z = ground + 6f;
                position += new Vector3(RandomRange(-9f, 9f), RandomRange(-9f, 9f), RandomRange(-4f, 8f));
                CreateParticle(fromGround ? GroundEmber : Ember, position, Vector3.Zero, color);
            }
        }

        protected override void OnParticleCreated(ref SourceParticle particle)
        {
            if (particle.Type == Glow)
            {
                particle.MaxLifeTime = particle.LifeTime = RandomRange(0.9f, 1.4f);
                particle.Scale = RandomRange(95f, 150f);
                particle.Velocity = Vector3.Zero;
                return;
            }

            bool fromGround = particle.Type == GroundEmber;
            particle.MaxLifeTime = particle.LifeTime = RandomRange(0.5f, fromGround ? 0.8f : 1.1f);
            particle.Scale = RandomRange(16f, fromGround ? 42f : 32f);
            particle.Velocity = new Vector3(
                RandomRange(-14f, 14f),
                RandomRange(-14f, 14f),
                RandomRange(18f, fromGround ? 80f : 52f));
        }

        protected override void UpdateLiveParticle(ref SourceParticle particle, float dt)
        {
            // The glow belongs to the body and moves along with it; embers stay behind.
            if (particle.Type == Glow)
                particle.Position += _bodyMovement;
            else
                base.UpdateLiveParticle(ref particle, dt);
        }

        protected override float GetParticleScale(in SourceParticle particle, float lifeRatio, float distanceScale, float perspectiveScale)
        {
            float shrink = particle.Type == Glow ? 1f : 0.45f + 0.55f * lifeRatio;
            return particle.Scale / _texture.Width * shrink * distanceScale * perspectiveScale;
        }

        protected override Color GetParticleColor(in SourceParticle particle, float lifeRatio)
        {
            if (particle.Type == Glow)
                return new Color(particle.Light.X, particle.Light.Y, particle.Light.Z, 0.24f * MathF.Sin(lifeRatio * MathF.PI));

            // Quick fade in, slow fade out.
            float fade = MathF.Min(1f, (1f - lifeRatio) * 6f) * MathF.Min(1f, lifeRatio * 1.6f);
            return new Color(particle.Light.X, particle.Light.Y, particle.Light.Z, 0.95f * fade);
        }
    }
}
