using UnityEngine;
using Utils;

namespace Save
{
   public class CheckpointSaver : TriggerSave
   {
      [SerializeField] private Transform checkpoint;
   
      private void OnTriggerEnter2D(Collider2D other)
      {
         if (checkpoint == null || !CheckTags.CompareTagList(other.gameObject, tagToTriggerWith))
            return;

         if (other.TryGetComponent<PositionSaver>(out var positionSaver))
         {
            positionSaver.SavePosition(checkpoint.position);
         }
      }
   }
}
