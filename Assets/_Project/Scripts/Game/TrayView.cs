using System.Collections.Generic;
using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Game
{
    /// <summary>The three pieces under the board, shown smaller until picked up.</summary>
    public sealed class TrayView : MonoBehaviour
    {
        public float slotSpacing = 3f;
        public float trayScale = 0.6f;
        public float slotHalfSize = 1.5f;
        [Range(0.5f, 1f)] public float cellInset = 0.9f;

        private readonly PieceView[] _pieces = new PieceView[PieceGenerator.TraySize];

        public float TrayScale => trayScale;

        public void Show(IReadOnlyList<Piece?> tray, CosmeticLook look)
        {
            for (int i = 0; i < _pieces.Length; i++)
            {
                var view = Get(i);
                if (i < tray.Count && tray[i].HasValue)
                {
                    int sport = tray[i].Value.Sport;
                    var sprite = look.Block(sport);
                    view.Show(tray[i].Value, sprite, look.CellScale(sprite, cellInset), look.BlockTint(sport));
                    ReturnHome(i);
                }
                else
                {
                    view.Hide();
                }
            }
        }

        public PieceView Get(int index)
        {
            if (_pieces[index] == null)
            {
                var go = new GameObject($"Slot {index}");
                go.transform.SetParent(transform, false);
                _pieces[index] = go.AddComponent<PieceView>();
            }
            return _pieces[index];
        }

        public Vector3 SlotCenter(int index) => transform.position + new Vector3((index - 1) * slotSpacing, 0f, 0f);

        /// <summary>Index of the slot whose square contains the world point, or -1.</summary>
        public int SlotAt(Vector3 world)
        {
            for (int i = 0; i < _pieces.Length; i++)
            {
                var d = world - SlotCenter(i);
                if (Mathf.Abs(d.x) <= slotHalfSize && Mathf.Abs(d.y) <= slotHalfSize) return i;
            }
            return -1;
        }

        public void ReturnHome(int index)
        {
            var view = Get(index);
            view.transform.localScale = Vector3.one * trayScale;
            view.transform.position = SlotCenter(index) - view.LocalCenter * trayScale;
            view.SetDragging(false);
        }
    }
}
