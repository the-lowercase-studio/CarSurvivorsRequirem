using System.Collections.Generic;
using Assets.Scripts.Enemies.Base;
using Assets.Scripts.Spawners.Enemies.Elites;

namespace Assets.Scripts.Spawners.Enemies
{
    public sealed class GameplayActiveEnemiesProvider : IActiveEnemiesProvider
    {
        private readonly EnemiesSpawner _enemiesSpawner;
        private readonly EliteEnemySpawner _eliteEnemySpawner;

        public GameplayActiveEnemiesProvider(EnemiesSpawner enemiesSpawner, EliteEnemySpawner eliteEnemySpawner)
        {
            _enemiesSpawner = enemiesSpawner;
            _eliteEnemySpawner = eliteEnemySpawner;
        }

        public int CopyActiveEnemies(List<Enemy> buffer)
        {
            _enemiesSpawner.CopyActiveEnemies(buffer);
            _eliteEnemySpawner.AppendActiveEnemies(buffer);
            return buffer.Count;
        }
    }
}
