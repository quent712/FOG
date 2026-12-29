using UnityEngine;

namespace Save
{
    public class PositionSaver : ISaver
    {
        public string SpecificName => specificName;
        private Vector3 initialPosition;

        private void Awake()
        {
            initialPosition = transform.position;
        }

        public override void Save()
        {
            SavePosition(transform.position);
        }

        public void SavePosition(Vector3 position)
        {
            SaveManager.Save($"{name}_{specificName}", JsonUtility.ToJson(position));
        }

        public override void Load()
        {
            var positionString = SaveManager.Load($"{name}_{specificName}");
            transform.position = string.IsNullOrEmpty(positionString)
                ? initialPosition
                : JsonUtility.FromJson<Vector3>(positionString);
        }
    }
}
