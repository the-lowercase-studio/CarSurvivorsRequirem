using System;
using Assets.Scripts.Enemies;
using Assets.Scripts.Enemies.Bosses;
using Assets.Scripts.GameFlow;
using Assets.Scripts.Navigation.GridSystem;
using Assets.Scripts.LevelSystem.Exp;
using Assets.Scripts.Player;
using Assets.Scripts.PowerUps.Armor;
using Assets.Scripts.PowerUps.FireTails;
using Assets.Scripts.PowerUps.Freeze;
using Assets.Scripts.PowerUps.Nuke;
using Assets.Scripts.PowerUps.Shield;
using Assets.Scripts.Skills.UpgradeFlow;
using Assets.Scripts.Spawners.Enemies;
using Assets.Scripts.Spawners.Enemies.Elites;
using Assets.Scripts.Spawners.GridSpace;
using Assets.Scripts.Spawners.Swarm;
using Assets.Scripts.Spawners.WorldSpace;
using Assets.Scripts.UI.Death;
using Assets.Scripts.UI.DevConsole;
using Assets.Scripts.UI.EndOfRun;
using Assets.Scripts.UI.HUD;
using Assets.Scripts.UI.Input;
using Assets.Scripts.UI.Level;
using Assets.Scripts.UI.Pause;
using Assets.Scripts.UI.Skills;
using Assets.Scripts.Waves;
using Assets.Scripts.VFX;
using Reflex.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Assets.Scripts.ReflexDI
{
    public class DefaultGameplaySceneInstaller : MonoBehaviour, IInstaller
    {
        [SerializeField] private PlayerManager _playerManager;
        [SerializeField] private PlayerDeathPresenter _playerDeathPresenter;
        [SerializeField] private SkillsStatsPresenter _skillsStatsPresenter;
        [SerializeField] private PausePresenter _pausePresenter;
        [SerializeField] private PlayerLevelPresenter _playerLevelPresenter;
        [SerializeField] private SkillsVisualPresenter _skillsVisualPresenter;
        [SerializeField] private GridManager _gridManager;
        [SerializeField] private EnemiesSpawner _enemiesSpawner;
        [SerializeField, Tooltip("Scene-owned pool and placement owner for next-tier elite enemies.")]
        private EliteEnemySpawner _eliteEnemySpawner;
        [SerializeField, Tooltip("Shared elite wave policy and collectible rewards.")]
        private EliteSpawnConfigSO _eliteSpawnConfig;
        [SerializeField] private TimerPresenter _timerPresenter;
        [SerializeField] private PlayerSkillsHUDPresenter _playerSkillsHUDPresenter;
        [SerializeField] private ExpParticleSpawner _expParticleSpawner;
        [SerializeField] private CollectibleDropNotifier _collectibleDropNotifier;
        [SerializeField] private DropAnimationConfiguration _dropAnimationConfiguration;
        [SerializeField] private WaveManager _waveManager;
        [SerializeField] private SwarmNotificationPresenter _swarmNotificationPresenter;
        [SerializeField] private SwarmSpawner _swarmSpawner;
        [SerializeField] private BossHUDPresenter _bossHUDPresenter;
        [SerializeField] private BossEncounterService _bossEncounterService;
        [SerializeField] private Assets.Scripts.Cameras.CinemachineCombatFollowOffsetController _cinemachineCombatFollowOffsetController;
        [SerializeField] private ArenaLeashWarningPresenter _arenaLeashWarningPresenter;
        [SerializeField] private DevConsolePresenter _devConsolePresenter;
        [SerializeField] private GameplayDevCommandsRegistrar _devCommandsRegistrar;
        [SerializeField] private Camera _mainCamera;
        [SerializeField] private Volume _postProcessVolume;
        [SerializeField, Tooltip("Scene-owned independent explosion presentation pool.")]
        private ExplosionVfxPool _explosionVfxPool;
        [SerializeField] private NukeEffectService _nukeEffectService;
        [SerializeField] private TimeFreezeService _timeFreezeService;
        [SerializeField] private BubbleShieldService _bubbleShieldService;
        [SerializeField] private ArmorService _armorService;
        [SerializeField] private FireTailsService _fireTailsService;
        [SerializeField] private UiInputScope _uiInputScope;
        [SerializeField] private TierVisualThemeController _tierVisualThemeController;
        [SerializeField] private DemoThankYouPresenter _demoThankYouPresenter;

        public Camera MainCamera => _mainCamera;

        public void InstallBindings(ContainerBuilder builder)
        {
            if (_uiInputScope == null)
            {
                throw new System.InvalidOperationException($"[{nameof(DefaultGameplaySceneInstaller)}] _uiInputScope is unassigned.");
            }

            if (_eliteEnemySpawner == null || _eliteSpawnConfig == null || _enemiesSpawner == null
                || _waveManager == null || _swarmSpawner == null || _mainCamera == null)
            {
                throw new InvalidOperationException("Gameplay scene requires elite tuning, an elite spawner, standard wave placement, waves, Swarms, and a camera.");
            }
            _eliteSpawnConfig.ValidateConfiguration();

            builder.AddSingleton(_uiInputScope);
            //Camera
            builder.AddSingleton(_mainCamera);
            if (_cinemachineCombatFollowOffsetController != null)
            {
                builder.AddSingleton(_cinemachineCombatFollowOffsetController, typeof(Assets.Scripts.Cameras.ICinemachineCombatFollowOffsetController));
            }

            //Player
            builder.AddSingleton(_playerManager, typeof(IPlayerManager));
            if (_playerManager != null)
            {
                ISkillUpgradePresenter skillUpgradePresenter = _playerManager.GetComponentInChildren<ISkillUpgradePresenter>();
                if (skillUpgradePresenter != null)
                {
                    builder.AddSingleton(skillUpgradePresenter, typeof(ISkillUpgradePresenter));
                }
            }

            //UI Presenters
            if (_skillsStatsPresenter == null || _pausePresenter == null)
            {
                throw new System.InvalidOperationException("Gameplay scene requires skills stats and pause presenter bindings.");
            }
            builder.AddSingleton(_skillsStatsPresenter, typeof(ISkillsStatsPresenter));
            builder.AddSingleton(_pausePresenter, typeof(IPausePresenter));
            builder.AddSingleton(_playerDeathPresenter, typeof(IPlayerDeathPresenter));
            if (_demoThankYouPresenter != null)
            {
                builder.AddSingleton(_demoThankYouPresenter, typeof(IDemoThankYouPresenter));
            }
            builder.AddSingleton(_playerLevelPresenter, typeof(IPlayerLevelPresenter));
            builder.AddSingleton(_skillsVisualPresenter, typeof(ISkillsVisualPresenter));
            builder.AddSingleton(_timerPresenter, typeof(ITimerPresenter));
            if (_bossHUDPresenter != null)
            {
                builder.AddSingleton(_bossHUDPresenter, typeof(IBossHUDPresenter));
            }
            if (_arenaLeashWarningPresenter != null)
            {
                builder.AddSingleton(_arenaLeashWarningPresenter, typeof(IArenaLeashWarningPresenter));
            }
            if (_playerSkillsHUDPresenter != null)
            {
                builder.AddSingleton(_playerSkillsHUDPresenter, typeof(IPlayerSkillsHUDPresenter));
            }

            //Dev Console
            builder.AddSingleton(typeof(DevConsoleService), typeof(IDevConsoleService));
            if (_devConsolePresenter != null)
            {
                builder.AddSingleton(_devConsolePresenter, typeof(IDevConsolePresenter));
            }
            if (_devCommandsRegistrar != null)
            {
                builder.AddSingleton(_devCommandsRegistrar, typeof(IGameplayDevCommandsRegistrar));
            }

            //Grid System
            builder.AddSingleton(_gridManager, typeof(IGridManager));

            //Skill Upgrade Flow
            builder.AddSingleton(typeof(SkillUpgradeFlow), typeof(ISkillUpgradeFlow));

            //Spawners
            builder.AddSingleton(_enemiesSpawner, typeof(IOnRandomGridPosSpawner<EnemiesSpawner>),
                typeof(IEnemyWaveSpawner), typeof(ISwarmEnemySpawner),
                typeof(IEnemySpawnDifficultyController), typeof(IStandardWavePlacement));
            builder.AddSingleton(new GameplayActiveEnemiesProvider(_enemiesSpawner, _eliteEnemySpawner), typeof(IActiveEnemiesProvider));
            builder.AddSingleton(_eliteSpawnConfig);
            builder.AddSingleton(typeof(EliteSpawnDirector), typeof(IEliteSpawnDirector));
            builder.AddSingleton(_collectibleDropNotifier, typeof(ICollectibleDropNotifier));
            builder.AddSingleton(_collectibleDropNotifier, typeof(ICollectibleDropSuppressor));
            builder.AddSingleton(_dropAnimationConfiguration);
            builder.AddSingleton(_expParticleSpawner, typeof(IInWorldSpaceSpawner<ExpParticleSpawner, float>));

            //Waves & Swarms
            builder.AddSingleton(_waveManager, typeof(IWaveFreezer), typeof(IStandardWaveSource));
            builder.AddSingleton(_swarmSpawner, typeof(ISwarmFreezer), typeof(ISwarmPhaseProvider));

            //Boss Management
            if (_bossEncounterService != null)
            {
                builder.AddSingleton(_bossEncounterService, typeof(IBossEncounterService));
            }

            //Swarm UI
            builder.AddSingleton(_swarmNotificationPresenter, typeof(ISwarmNotificationPresenter));

            //Post Processing & Tier Visuals
            builder.AddSingleton(_postProcessVolume);
            if (_tierVisualThemeController != null)
            {
                builder.AddSingleton(_tierVisualThemeController, typeof(ITierVisualThemeController));
            }

            if (_explosionVfxPool == null)
            {
                throw new System.InvalidOperationException("Gameplay scene requires an authored explosion VFX pool.");
            }
            builder.AddSingleton(_explosionVfxPool, typeof(IExplosionVfxPool));

            //Power-Up Services
            if (_nukeEffectService == null || _timeFreezeService == null || _bubbleShieldService == null || _armorService == null || _fireTailsService == null)
            {
                throw new System.InvalidOperationException("Gameplay scene requires authored Nuke, TimeFreeze, BubbleShield, Armor, and FireTails effect services.");
            }
            builder.AddSingleton(_timeFreezeService, typeof(ITimeFreezeState));
            builder.AddSingleton(_bubbleShieldService, typeof(IBubbleShield));
            builder.AddSingleton(_armorService, typeof(IArmorService));
            builder.AddSingleton(_fireTailsService, typeof(IFireTailsService));
        }
    }
}
