using System.Collections.Generic;
using UnityEngine;

namespace Hordebreak.Data
{
    /// <summary>
    /// Every place in the game: the lobby the hero starts in, and the stages in the order their gates stand there.
    /// <code>
    /// SceneFlow.Load(catalog.Lobby.SceneName); // back to the lobby
    /// </code>
    /// </summary>
    [CreateAssetMenu(menuName = "Hordebreak/Stage Catalog", fileName = "StageCatalog")]
    public sealed class StageCatalog : ScriptableObject
    {
        [SerializeField] private StageDefinition lobby;
        [SerializeField] private List<StageDefinition> stages = new List<StageDefinition>();

        public StageDefinition Lobby => lobby;
        public IReadOnlyList<StageDefinition> Stages => stages;
    }
}
