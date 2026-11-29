namespace Assets.Scripts.Skills.PlayerSkills.Drone.Constants
{
    public static class DroneConstants
    {
        public const int MAX_DRONES = 3;
        public const float DEFAULT_HOVER_HEIGHT = 1.25f;
        public const float DEFAULT_PLAYER_DETECTION_RADIUS = 15f;
        public const float DEFAULT_DRONE_ATTACK_RADIUS = 7.5f;
        public const float DEFAULT_COMBAT_ORBIT_RADIUS = 3.5f;
        public const float DEFAULT_ANCHOR_INNER_RADIUS = 2.5f;
        public const float DEFAULT_ANCHOR_OUTER_RADIUS = 4.0f;
        public const float DEFAULT_FLIGHT_SPEED = 13f;
        public const float DEFAULT_RETURN_CATCHUP_SPEED = 22f;
        public const float DEFAULT_COMBAT_ORBIT_SPEED = 3.8f;
        public const float DEFAULT_ROTATION_SPEED = 540f;
        public const float ROTATION_SMOOTH_TIME = 0.15f;
        public const float DEFAULT_RESPAWN_COOLDOWN = 10f;
        public const float DEFAULT_REGENERATION_INTERVAL = 1f;
        public const float DEFAULT_POST_KILL_RETARGET_DELAY = 0.25f;
        public const float DEFAULT_TRACER_SPEED = 70f;
        public const float MAX_TRACER_LIFETIME = 0.5f;
        public const float MIN_TRACER_SPAWN_DISTANCE = 0.2f;
        public const int DEFAULT_IMPACT_SPARK_COUNT = 6;
        public const float TARGET_EVALUATION_INTERVAL = 0.1f;
        public const float GROUND_PROBE_HEIGHT_OFFSET = 3f;
        public const float GROUND_PROBE_DISTANCE = 8f;
        public const int ANCHOR_SECTOR_COUNT = 3;
        public const float ANCHOR_SECTOR_PADDING_DEGREES = 15f;
        public const float ARRIVAL_DISTANCE_SQR = 0.04f;
        public const float MIN_TARGET_ORBIT_RADIUS = 0.25f;
        public const float DEFAULT_AIM_HEIGHT_OFFSET = 0.75f;
        public const float HOVER_BOB_AMPLITUDE = 0.08f;
        public const float HOVER_BOB_FREQUENCY = 3.2f;
        public const float OBSTACLE_CAPSULE_BOTTOM_CENTER_OFFSET_Y = -0.37f;
        public const float OBSTACLE_CAPSULE_TOP_CENTER_OFFSET_Y = -0.25f;
        public const float OBSTACLE_CHECK_RADIUS = 0.48f;
        public const float OBSTACLE_SAFETY_BUFFER = 0.08f;
        public const float ORBIT_DIRECTION_FLIP_COOLDOWN = 0.25f;
        public const float DRONE_EXPLOSION_VFX_RADIUS = 1.2f;
        public const string SHOOT_AUDIO_KEY = "Shoot";
        public const string DEATH_AUDIO_KEY = "Death";
    }
}
