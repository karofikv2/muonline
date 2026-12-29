using System;
using System.Collections.Generic;
using System.Globalization;
using Client.Main.Controllers;
using Client.Main.Graphics;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game.PauseMenu.Settings
{
    /// <summary>
    /// Categories and options of the settings window. To add an option, append a SettingToggle / SettingSlider /
    /// SettingChoice to the category builder; side effects that touch the engine belong in <see cref="SettingsActions"/>.
    /// </summary>
    internal static class SettingsCatalog
    {
        private static readonly int[] MsaaSampleChoices = { 0, 2, 4, 8 };

        /// <summary>Every option of every category, with its "Category/Label" key.</summary>
        public static IEnumerable<(string Key, SettingOption Option)> AllOptions()
        {
            foreach (var category in Create(() => { }))
            {
                if (category.Icon == "advanced")
                    continue;   // debug views: never restored
                foreach (var option in category.Build())
                    if (option is not SettingHeader && option.Persist)
                        yield return ($"{category.Name}/{option.Label}", option);
            }
        }

        /// <summary>The categories for this platform: on Android without the options marked as desktop only.</summary>
        public static List<SettingsCategory> Create(Action rebuild)
        {
            var categories = CreateAll(rebuild);
            if (!OperatingSystem.IsAndroid())
                return categories;

            categories.RemoveAll(category => category.Icon == "advanced");
            return categories.ConvertAll(category => new SettingsCategory
            {
                Name = category.Name,
                Icon = category.Icon,
                Subtitle = category.Subtitle,
                Build = () => WithoutDesktopOptions(category.Build())
            });
        }

        private static List<SettingOption> WithoutDesktopOptions(List<SettingOption> options)
        {
            options.RemoveAll(option => option.DesktopOnly);

            // Drop headings which lost all of their options.
            for (int i = options.Count - 1; i >= 0; i--)
                if (options[i] is SettingHeader && (i == options.Count - 1 || options[i + 1] is SettingHeader))
                    options.RemoveAt(i);
            return options;
        }

        private static List<SettingsCategory> CreateAll(Action rebuild) => new()
        {
            new SettingsCategory { Name = "Hiển thị", Icon = "display", Subtitle = "Độ nét và tốc độ khung hình", Build = () => BuildDisplay(rebuild) },
            new SettingsCategory { Name = "Đồ họa", Icon = "graphics", Subtitle = "Chất lượng hình ảnh và hiệu ứng", Build = BuildGraphics },
            new SettingsCategory { Name = "Ánh sáng", Icon = "lighting", Subtitle = "Nắng và ánh sáng", Build = BuildLighting },
            new SettingsCategory { Name = "Âm thanh", Icon = "audio", Subtitle = "Nhạc nền và âm thanh", Build = BuildAudio },
            new SettingsCategory { Name = "Giao diện", Icon = "interface", Subtitle = "Kiểu giao diện và thông tin trên màn hình", Build = BuildInterface },
            new SettingsCategory { Name = "Hiệu năng", Icon = "performance", Subtitle = "Tốc độ cập nhật và tối ưu cho máy yếu", Build = BuildPerformance },
            new SettingsCategory { Name = "Nâng cao", Icon = "advanced", Subtitle = "Dành cho lập trình viên", Build = BuildAdvanced },
        };

        // --- Categories ---------------------------------------------------------------------------------

        private static List<SettingOption> BuildDisplay(Action rebuild)
        {
            var list = new List<SettingOption> { new SettingHeader { Label = "Màn hình" } };

            var settings = MuGame.AppSettings?.Graphics;
            if (settings != null)
            {
                var resolutions = SettingsActions.SupportedResolutions(settings.IsFullScreen && !settings.IsBorderless);
                var labels = resolutions.ConvertAll(r => $"{r.X} x {r.Y}");
                list.Add(new SettingChoice
                {
                    Label = "Resolution",
                    DesktopOnly = true,
                    Persist = false,
                    Description = "Window or screen size. 16:9 modes keep the interface proportions intact.",
                    Choices = labels,
                    IsAvailable = () => !settings.IsBorderless,
                    GetIndex = () => resolutions.FindIndex(r => r.X == settings.Width && r.Y == settings.Height),
                    SetIndex = i => SettingsActions.SetResolution(resolutions[i].X, resolutions[i].Y)
                });
                list.Add(new SettingChoice
                {
                    Label = "Window Mode",
                    DesktopOnly = true,
                    Persist = false,
                    Description = "Borderless uses the monitor's desktop resolution.",
                    Choices = new[] { "Windowed", "Borderless", "Fullscreen" },
                    GetIndex = () => (int)(settings.IsBorderless ? WindowMode.Borderless :
                        settings.IsFullScreen ? WindowMode.Fullscreen : WindowMode.Windowed),
                    SetIndex = i =>
                    {
                        SettingsActions.SetWindowMode((WindowMode)i);
                        rebuild(); // fullscreen limits the resolution list to adapter modes
                    }
                });
            }

            float[] scales = GraphicsQualityManager.IsPhone
                ? new[] { 0.375f, 0.5f, 0.6f, 0.75f, 0.9f, 1f }
                : new[] { 0.375f, 0.5f, 0.6f, 0.75f, 0.9f, 1f, 1.25f, 1.5f, 2f, 3f };
            list.Add(new SettingChoice
            {
                Label = "Độ nét 3D",
                Description = "Độ phân giải bên trong game. Dưới 100% thì nhanh và đỡ nóng máy hơn.",
                Choices = Array.ConvertAll(scales, s => (s * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%"),
                GetIndex = () => Array.FindIndex(scales, s => MathF.Abs(Constants.RENDER_SCALE - s) < 0.01f),
                SetIndex = i => SettingsActions.SetRenderScale(scales[i])
            });

            list.Add(new SettingHeader { Label = "Tốc độ khung hình" });
            list.Add(new SettingToggle
            {
                Label = "Đồng bộ dọc (V-Sync)",
                Description = "Khớp với tần số quét của màn hình để hình không bị xé.",
                Get = () => !Constants.DISABLE_VSYNC,
                Set = SettingsActions.SetVSync
            });
            list.Add(new SettingToggle
            {
                Label = "Không giới hạn FPS",
                DesktopOnly = true,
                Description = "Chạy nhanh hết mức, tắt V-Sync.",
                Get = () => Constants.UNLIMITED_FPS,
                Set = SettingsActions.SetUnlimitedFps
            });
            return list;
        }

        private static List<SettingOption> BuildGraphics()
        {
            // Medium and High turn on shaders which freeze the game on phones, so Android only offers the light ones.
            GraphicsQualityPreset[] presets = GraphicsQualityManager.IsPhone
                ? new[] { GraphicsQualityPreset.Auto, GraphicsQualityPreset.Low }
                : new[] { GraphicsQualityPreset.Auto, GraphicsQualityPreset.Low, GraphicsQualityPreset.Medium, GraphicsQualityPreset.High };
            string[] presetNames = { "Tự động", "Thấp", "Vừa", "Cao" };
            Constants.ShadowQuality[] shadows =
            {
                Constants.ShadowQuality.Off, Constants.ShadowQuality.Low, Constants.ShadowQuality.Medium,
                Constants.ShadowQuality.High, Constants.ShadowQuality.Ultra
            };

            return new List<SettingOption>
            {
                new SettingHeader { Label = "Chất lượng" },
                new SettingChoice
                {
                    Label = "Mức chất lượng",
                    Persist = false,
                    Description = "Tự động chọn mức hợp với máy. Trên điện thoại chỉ dùng mức nhẹ để game không bị đơ.",
                    Choices = presetNames[..presets.Length],
                    GetIndex = () => Array.IndexOf(presets, GraphicsQualityManager.UserPreset),
                    SetIndex = i => SettingsActions.ApplyQualityPreset(presets[i])
                },
                new SettingToggle
                {
                    Label = "High Quality Textures",
                    DesktopOnly = true,
                    Description = "Use full resolution textures for the world and characters.",
                    Get = () => Constants.HIGH_QUALITY_TEXTURES,
                    Set = v => Constants.HIGH_QUALITY_TEXTURES = v
                },
                new SettingToggle
                {
                    Label = "Remastered Textures",
                    DesktopOnly = true,
                    Persist = false,
                    Description = "Detailed high resolution textures for buildings, walls, ground and water. Off shows the original ones.",
                    Get = () => Constants.REMASTERED_TEXTURES,
                    Set = SettingsActions.SetRemasteredTextures
                },
                new SettingToggle
                {
                    Label = "Anti-Aliasing (FXAA)",
                    DesktopOnly = true,
                    Description = "Smooth jagged edges with a fast post-process filter.",
                    Get = () => GraphicsManager.Instance.IsFXAAEnabled,
                    Set = v => GraphicsManager.Instance.IsFXAAEnabled = v
                },
                new SettingChoice
                {
                    Label = "Anti-Aliasing (MSAA)",
                    DesktopOnly = true,
                    Description = "Hardware edge smoothing of models and terrain. Sharper than FXAA; 4x is a good balance, 8x costs more GPU.",
                    Choices = new[] { "Off", "2x", "4x", "8x" },
                    GetIndex = () => Array.IndexOf(MsaaSampleChoices, Constants.MSAA_SAMPLES),
                    SetIndex = i => Constants.MSAA_SAMPLES = MsaaSampleChoices[Math.Clamp(i, 0, MsaaSampleChoices.Length - 1)]
                },
                new SettingToggle
                {
                    Label = "Grass",
                    DesktopOnly = true,
                    Description = "Draw grass on the terrain.",
                    Get = () => Constants.DRAW_GRASS,
                    Set = SettingsActions.SetGrass
                },
                new SettingToggle
                {
                    Label = "Shadows on Grass",
                    DesktopOnly = true,
                    Description = "Shadows of characters and objects fall on the grass blades, not only on the ground under them.",
                    Get = () => GroundShadowMask.Enabled,
                    Set = v => GroundShadowMask.Enabled = v,
                    IsAvailable = () => Constants.DRAW_GRASS
                },
                new SettingToggle
                {
                    Label = "Mặt đất tự nhiên",
                    Description = "Làm nền đất bớt lặp lại hoa văn.",
                    Get = () => Constants.TERRAIN_ANTI_TILING,
                    Set = v => Constants.TERRAIN_ANTI_TILING = v
                },
                new SettingToggle
                {
                    Label = "Vệt vũ khí",
                    Description = "Vệt sáng khi vung vũ khí.",
                    Get = () => Constants.ENABLE_WEAPON_TRAIL,
                    Set = v => Constants.ENABLE_WEAPON_TRAIL = v
                },
                new SettingToggle
                {
                    Label = "Hiệu ứng màn hình chờ",
                    Description = "Ánh sáng, nước, sương ở màn hình đăng nhập và chọn nhân vật.",
                    Get = () => Constants.ENABLE_MENU_SCENE_EFFECTS,
                    Set = v => Constants.ENABLE_MENU_SCENE_EFFECTS = v
                },
                new SettingToggle
                {
                    Label = "World Glow (Bloom)",
                    DesktopOnly = true,
                    Description = "Soft glow around fire, spells and lamps, with a light colour grade and vignette. Costs a few post-process passes.",
                    Get = () => Constants.ENABLE_WORLD_BLOOM,
                    Set = v => Constants.ENABLE_WORLD_BLOOM = v
                },
                new SettingToggle
                {
                    Label = "Map Colour Grading",
                    DesktopOnly = true,
                    Description = "Per-map colour mood (warm Lorencia, cold Devias, teal Atlans...). Needs World Glow.",
                    Get = () => Constants.ENABLE_MAP_COLOR_GRADE,
                    Set = v => Constants.ENABLE_MAP_COLOR_GRADE = v
                },
                new SettingToggle
                {
                    Label = "Ambient Occlusion (SSAO)",
                    DesktopOnly = true,
                    Description = "Darkens creases and where models meet the ground. Extra depth pass, about 1-2 ms. Needs World Glow.",
                    Get = () => Constants.ENABLE_SSAO,
                    Set = v => Constants.ENABLE_SSAO = v
                },
                new SettingSlider
                {
                    Label = "SSAO Strength",
                    DesktopOnly = true,
                    Description = "How dark the ambient occlusion gets. 100% is the default; 0% skips the SSAO passes.",
                    Min = 0f,
                    Max = 200f,
                    Step = 10f,
                    Get = () => Constants.SSAO_STRENGTH * 100f,
                    Set = v => Constants.SSAO_STRENGTH = v / 100f
                },
                new SettingToggle
                {
                    Label = "Height Fog",
                    DesktopOnly = true,
                    Description = "Low-lying mist in valleys and dungeons on maps that define it.",
                    Get = () => Constants.ENABLE_HEIGHT_FOG,
                    Set = v => Constants.ENABLE_HEIGHT_FOG = v
                },
                new SettingSlider
                {
                    Label = "Character Rim Light",
                    DesktopOnly = true,
                    Description = "Soft light on the edges of characters and monsters so they stand out from the background.",
                    Min = 0f,
                    Max = 100f,
                    Step = 5f,
                    Get = () => Constants.RIM_LIGHT_STRENGTH * 100f,
                    Set = v => Constants.RIM_LIGHT_STRENGTH = v / 100f
                },
                new SettingHeader { Label = "Shadows" },
                new SettingChoice
                {
                    Label = "Shadow Quality",
                    DesktopOnly = true,
                    Description = "Shadow map resolution and distance: Low 512px, Medium/High 1024px, Ultra 2048px.",
                    Choices = new[] { "Off", "Low", "Medium", "High", "Ultra" },
                    GetIndex = () => Array.IndexOf(shadows, Constants.GetCurrentShadowQuality()),
                    SetIndex = i =>
                    {
                        Constants.ApplyShadowQualityPreset(shadows[i]);
                        SettingsActions.OnShadowSettingChanged();
                    }
                },
                new SettingToggle
                {
                    Label = "Shadow Mapping",
                    DesktopOnly = true,
                    Description = "Real-time shadows cast by the sun. Enabling it picks Medium quality if shadows were off.",
                    Get = () => Constants.ENABLE_SHADOW_MAPPING,
                    Set = v =>
                    {
                        Constants.ENABLE_SHADOW_MAPPING = v;
                        if (v && Constants.GetCurrentShadowQuality() == Constants.ShadowQuality.Off)
                            Constants.ApplyShadowQualityPreset(Constants.ShadowQuality.Medium);
                        SettingsActions.OnShadowSettingChanged();
                    }
                },
                new SettingToggle
                {
                    Label = "Monster Mesh Shadows",
                    DesktopOnly = true,
                    Persist = false,
                    Description = "Always give monsters full mesh shadows instead of simple blob shadows.",
                    Get = () => MuGame.AppSettings?.Graphics?.ForceMonsterMeshShadows == true,
                    Set = v =>
                    {
                        var graphics = MuGame.AppSettings?.Graphics;
                        if (graphics == null)
                            return;
                        graphics.ForceMonsterMeshShadows = v;
                        MuGame.PersistMonsterShadowMode(v);
                        SettingsActions.OnShadowSettingChanged();
                    }
                },
            };
        }

        private static List<SettingOption> BuildLighting() => new()
        {
            new SettingHeader { Label = "Mặt trời" },
            new SettingToggle
            {
                Label = "Ánh nắng",
                Description = "Nắng chiếu theo hướng trong map.",
                Get = () => Constants.SUN_ENABLED,
                Set = v => Constants.SUN_ENABLED = v
            },
            new SettingToggle
            {
                Label = "Ngày và đêm",
                Description = "Mặt trời di chuyển theo giờ thật.",
                Get = () => Constants.ENABLE_DAY_NIGHT_CYCLE,
                Set = v =>
                {
                    Constants.ENABLE_DAY_NIGHT_CYCLE = v;
                    if (!v)
                        SunCycleManager.ResetToDefault();
                }
            },
            new SettingChoice
            {
                Label = "Hướng nắng",
                Description = "Nắng chiếu từ phía nào.",
                Choices = new[] { "Tây", "Đông" },
                GetIndex = () => Constants.SUN_DIRECTION.X >= 0f ? 1 : 0,
                SetIndex = i =>
                {
                    var dir = Constants.SUN_DIRECTION;
                    if (dir.LengthSquared() < 0.0001f)
                        dir = new Vector3(1f, 0f, -0.6f);
                    dir.X = Math.Abs(dir.X) * (i == 1 ? 1f : -1f);
                    Constants.SUN_DIRECTION = dir;
                }
            },
            new SettingSlider
            {
                Label = "Độ sáng của nắng",
                Description = "Nắng sáng nhiều hay ít.",
                Get = () => Constants.SUN_STRENGTH * 100f,
                Set = v => Constants.SUN_STRENGTH = MathHelper.Clamp(v, 0f, 200f) / 100f,
                Max = 200f,
                Step = 5f
            },
            new SettingSlider
            {
                Label = "Độ tối của bóng",
                Description = "Vùng không có nắng tối tới mức nào.",
                Get = () => Constants.SUN_SHADOW_STRENGTH * 100f,
                Set = v => Constants.SUN_SHADOW_STRENGTH = MathHelper.Clamp(v, 0f, 100f) / 100f,
                Step = 5f
            },
            new SettingHeader { Label = "Ánh sáng và chất liệu" },
            new SettingToggle
            {
                Label = "Dynamic Lights",
                DesktopOnly = true,
                Description = "Torches, spells and effects light up their surroundings.",
                Get = () => Constants.ENABLE_DYNAMIC_LIGHTS,
                Set = v => Constants.ENABLE_DYNAMIC_LIGHTS = v
            },
            new SettingToggle
            {
                Label = "GPU Lighting Shader",
                DesktopOnly = true,
                Description = "Compute dynamic lighting per pixel on the GPU. Required for terrain GPU lighting.",
                Get = () => Constants.ENABLE_DYNAMIC_LIGHTING_SHADER,
                Set = v =>
                {
                    Constants.ENABLE_DYNAMIC_LIGHTING_SHADER = v;
                    if (!v)
                        Constants.ENABLE_TERRAIN_GPU_LIGHTING = false;
                }
            },
            new SettingToggle
            {
                Label = "Terrain GPU Lighting",
                DesktopOnly = true,
                Description = "Light the terrain with the GPU shader. Needs the GPU lighting shader.",
                Get = () => Constants.ENABLE_TERRAIN_GPU_LIGHTING,
                Set = v => Constants.ENABLE_TERRAIN_GPU_LIGHTING = v,
                IsAvailable = () => Constants.ENABLE_DYNAMIC_LIGHTING_SHADER
            },
            new SettingToggle
            {
                Label = "Ánh sáng đồ cường hóa",
                Persist = false, // ItemShaderGuard keeps the choice, restoring it here would undo its protection
                Description = "Đồ +3 trở lên, đồ hoàn hảo và đồ thần phát sáng. Tắt đi nếu máy giật.",
                Get = () => Constants.ENABLE_ITEM_MATERIAL_SHADER,
                Set = ItemShaderGuard.SetEnabled
            },
            new SettingToggle
            {
                Label = "Monster Material Shader",
                DesktopOnly = true,
                Description = "Material effects on monsters.",
                Get = () => Constants.ENABLE_MONSTER_MATERIAL_SHADER,
                Set = v => Constants.ENABLE_MONSTER_MATERIAL_SHADER = v
            },
        };

        private static List<SettingOption> BuildAudio() => new()
        {
            new SettingHeader { Label = "Nhạc" },
            new SettingToggle
            {
                Label = "Nhạc nền",
                Description = "Phát nhạc của map đang đứng.",
                Get = () => Constants.BACKGROUND_MUSIC,
                Set = v =>
                {
                    Constants.BACKGROUND_MUSIC = v;
                    SettingsActions.ApplyBackgroundMusicSetting(v);
                }
            },
            new SettingSlider
            {
                Label = "Âm lượng nhạc",
                Description = "Độ to của nhạc nền.",
                Get = () => Constants.BACKGROUND_MUSIC_VOLUME,
                Set = v =>
                {
                    Constants.BACKGROUND_MUSIC_VOLUME = v;
                    if (Constants.BACKGROUND_MUSIC)
                        SoundController.Instance.ApplyBackgroundMusicVolume();
                },
                Step = 5f,
                IsAvailable = () => Constants.BACKGROUND_MUSIC
            },
            new SettingHeader { Label = "Âm thanh" },
            new SettingToggle
            {
                Label = "Âm thanh",
                Description = "Tiếng đánh, chiêu, môi trường và giao diện.",
                Get = () => Constants.SOUND_EFFECTS,
                Set = v =>
                {
                    Constants.SOUND_EFFECTS = v;
                    SoundController.Instance.ApplySoundEffectsVolume();
                }
            },
            new SettingSlider
            {
                Label = "Âm lượng hiệu ứng",
                Description = "Độ to của các âm thanh.",
                Get = () => Constants.SOUND_EFFECTS_VOLUME,
                Set = v =>
                {
                    Constants.SOUND_EFFECTS_VOLUME = v;
                    SoundController.Instance.ApplySoundEffectsVolume();
                },
                Step = 5f,
                IsAvailable = () => Constants.SOUND_EFFECTS
            },
        };

        private static List<SettingOption> BuildInterface() => new()
        {
            new SettingHeader { Label = "Bố cục" },
            new SettingChoice
            {
                Label = "Kiểu giao diện",
                    Persist = false,
                Description = "Classic có nút cho điện thoại. Modern là kiểu dùng trên máy tính.",
                Choices = new[] { "Modern", "Classic" },
                GetIndex = () => UiThemeManager.CurrentId == UiThemeId.Classic ? 1 : 0,
                SetIndex = i => UiThemeManager.SetTheme(i == 1 ? UiThemeId.Classic : UiThemeId.Modern)
            },
            new SettingHeader { Label = "Nhân vật" },
            new SettingChoice
            {
                Label = "Hình cánh cấp 4",
                Description = "Đổi kiểu cánh cấp 4, chỉ số giữ nguyên.",
                Choices = Core.Utilities.Level4Wings.LookNames,
                GetIndex = () => Core.Utilities.Level4Wings.Look,
                SetIndex = SettingsActions.ApplyLevel4WingLook
            },
            new SettingHeader { Label = "Di chuyển và góc nhìn" },
            new SettingToggle
            {
                Label = "Đi mượt",
                Description = "Nhân vật đi theo đường cong mượt. Tắt thì đi từng ô như bản gốc.",
                Get = () => Constants.SMOOTH_PATH_CORNERS,
                Set = v =>
                {
                    Constants.SMOOTH_PATH_CORNERS = v;
                    Constants.CONTINUOUS_PATH_WALK = v;
                }
            },
            new SettingToggle
            {
                Label = "Góc nhìn mượt",
                Description = "Camera không giật theo chỗ gồ ghề.",
                Get = () => Constants.SMOOTH_CAMERA_HEIGHT,
                Set = v => Constants.SMOOTH_CAMERA_HEIGHT = v
            },
            new SettingToggle
            {
                Label = "Phóng gần khi mở túi",
                Description = "Mở túi trong thành thì camera lại gần để ngắm đồ.",
                Get = () => Constants.INVENTORY_CAMERA_SHOWCASE,
                Set = v => Constants.INVENTORY_CAMERA_SHOWCASE = v
            },
            new SettingHeader { Label = "Thông tin" },
            new SettingToggle
            {
                Label = "Bảng thông số",
                Description = "Hiện FPS và thông số đồ họa.",
                Get = () => Constants.SHOW_DEBUG_PANEL,
                Set = v =>
                {
                    Constants.SHOW_DEBUG_PANEL = v;
                    SettingsActions.ApplyDebugPanelSetting();
                }
            },
        };

        private static List<SettingOption> BuildPerformance() => new()
        {
            new SettingHeader { Label = "Tốc độ cập nhật" },
            PerformanceFpsSlider("Cử động", "Số lần cập nhật cử động nhân vật và quái mỗi giây.",
                () => Constants.ANIMATION_UPDATE_FPS,
                (graphics, fps) =>
                {
                    Constants.ANIMATION_UPDATE_FPS = fps;
                    if (graphics != null)
                        graphics.AnimationUpdateFps = fps;
                }),
            PerformanceFpsSlider("Ánh sáng", "Số lần tính lại ánh sáng mỗi giây.",
                () => Constants.DYNAMIC_LIGHT_UPDATE_FPS,
                (graphics, fps) =>
                {
                    Constants.DYNAMIC_LIGHT_UPDATE_FPS = fps;
                    if (graphics != null)
                        graphics.DynamicLightUpdateFps = fps;
                }),
            new SettingHeader { Label = "Phần cứng" },
            new SettingToggle
            {
                Label = "Optimize for Integrated GPU",
                DesktopOnly = true,
                Description = "Cheaper rendering paths for laptops and integrated graphics.",
                Get = () => Constants.OPTIMIZE_FOR_INTEGRATED_GPU,
                Set = v => Constants.OPTIMIZE_FOR_INTEGRATED_GPU = v
            },
            new SettingToggle
            {
                Label = "Dynamic Buffer Pool",
                DesktopOnly = true,
                Description = "Reuse GPU buffers between frames to reduce stutter.",
                Get = () => Constants.ENABLE_DYNAMIC_BUFFER_POOL,
                Set = DynamicBufferPool.SetEnabled
            },
            new SettingToggle
            {
                Label = "Đồ lấp lánh",
                DesktopOnly = true,
                Description = "Ánh sáng chạy trên đồ.",
                Get = () => Constants.ENABLE_ITEM_MATERIAL_ANIMATION,
                Set = v => Constants.ENABLE_ITEM_MATERIAL_ANIMATION = v
            },
            new SettingToggle
            {
                Label = "Tự giảm chất lượng",
                Description = "Tự hạ chất lượng khi máy chậm.",
                Get = () => Constants.ENABLE_LOW_QUALITY_SWITCH,
                Set = v => Constants.ENABLE_LOW_QUALITY_SWITCH = v
            },
            new SettingToggle
            {
                Label = "Giảm chất lượng màn hình đăng nhập",
                Description = "Màn hình đăng nhập dùng chất lượng thấp cho nhẹ.",
                Get = () => Constants.ENABLE_LOW_QUALITY_IN_LOGIN_SCENE,
                Set = v => Constants.ENABLE_LOW_QUALITY_IN_LOGIN_SCENE = v
            },
        };

        private static List<SettingOption> BuildAdvanced() => new()
        {
            new SettingHeader { Label = "Debug Views" },
            new SettingToggle
            {
                Label = "Bounding Boxes",
                Description = "Outline the bounds of every world object.",
                Get = () => Constants.DRAW_BOUNDING_BOXES,
                Set = v => Constants.DRAW_BOUNDING_BOXES = v
            },
            new SettingToggle
            {
                Label = "Interactive Bounding Boxes",
                Description = "Outline the bounds of clickable objects only.",
                Get = () => Constants.DRAW_BOUNDING_BOXES_INTERACTIVES,
                Set = v => Constants.DRAW_BOUNDING_BOXES_INTERACTIVES = v
            },
            new SettingToggle
            {
                Label = "Lighting Areas",
                Description = "Visualise the areas affected by dynamic lights.",
                Get = () => Constants.DEBUG_LIGHTING_AREAS,
                Set = v => Constants.DEBUG_LIGHTING_AREAS = v
            },
        };

        private static SettingSlider PerformanceFpsSlider(string label, string description, Func<int> get,
            Action<Client.Main.Configuration.GraphicsSettings, int> set) => new()
        {
            Label = label,
            Description = description,
            Get = () => get(),
            Set = value =>
            {
                int fps = Constants.ClampPerformanceFps((int)value);
                var graphics = MuGame.AppSettings?.Graphics;
                set(graphics, fps);
                if (graphics != null)
                    MuGame.PersistGraphicsPerformanceCaps(graphics.DynamicLightUpdateFps, graphics.AnimationUpdateFps);
            },
            Min = Constants.MIN_PERFORMANCE_FPS_CAP,
            Max = Constants.MAX_PERFORMANCE_FPS_CAP,
            Step = 1f,
            Suffix = " FPS",
            ApplyOnRelease = true,
            Persist = false
        };
    }
}
