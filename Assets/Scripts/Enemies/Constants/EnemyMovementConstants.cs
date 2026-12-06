namespace Assets.Scripts.Enemies.Constants
{
    public static class EnemyMovementConstants
    {
        public const float GROUND_CHECK_ORIGIN_Y = 1.5f;
        public const float GROUND_CHECK_DISTANCE = 3.5f;
        public const float GROUND_SNAP_LERP_SPEED = 20.0f;
        public const float FALL_GRAVITY = 25.0f;
        public const float FALL_DEATH_Y_THRESHOLD = -10.0f;
        public const float FALL_SUPPRESSION_Y_OFFSET = 1.0f;
        public const float MOVING_TO_POSITION_ACCURACY = 0.02f;
        public const float OBSTACLE_CHECK_RADIUS = 0.4f;
        public const float OBSTACLE_SAFETY_BUFFER = 0.1f;
        public const int KNOCKBACK_RECOVERY_MAX_CELLS = 3;
        public const float KNOCKBACK_RECOVERY_MAX_GROUND_HEIGHT_CHANGE = 0.5f;
        public const float DEFAULT_ACCELERATION_SPEED_MULTIPLIER = 4.0f;
        public const float MIN_VELOCITY_FOR_ROTATION_SQR = 0.001f;
        public const float WORLD_BOUNDARY_SAFETY_PADDING = 0.5f;
        public const float POST_RELOCATION_TELEPORT_GRACE_SECONDS = 3.0f;
    }
}
