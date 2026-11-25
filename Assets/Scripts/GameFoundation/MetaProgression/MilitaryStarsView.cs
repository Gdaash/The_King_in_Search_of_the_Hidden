using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.MetaProgression
{
    public sealed class MilitaryStarsView : MonoBehaviour
    {
        [SerializeField] private Image[] stars;
        [SerializeField] private Text overflowCount;
        [SerializeField] private bool alwaysCompact;
        [SerializeField] private Sprite veteranStar;
        private Sprite[] originalSprites;
        private Vector2[] originalSizes;
        private bool showingVeteran;

        private void Awake() => CacheOriginals();
        private void CacheOriginals()
        {
            if (originalSprites != null) return;
            originalSprites = new Sprite[stars.Length]; originalSizes = new Vector2[stars.Length];
            for (int i = 0; i < stars.Length; i++)
            {
                originalSprites[i] = stars[i].sprite; originalSizes[i] = stars[i].rectTransform.sizeDelta;
            }
        }

        public void SetStars(int count, int maximum = 10)
        {
            bool military = maximum == 10;
            count = Mathf.Clamp(count, 0, military ? MilitaryExperienceService.MaximumRank : maximum);
            CacheOriginals();
            bool veteran = military && MilitaryExperienceService.IsVeteran(count);
            if (veteran) count = MilitaryExperienceService.DisplayLevel(count);
            if (veteran != showingVeteran)
            {
                showingVeteran = veteran;
                for (int i = 0; i < stars.Length; i++)
                {
                    stars[i].sprite = veteran && veteranStar != null ? veteranStar : originalSprites[i];
                    stars[i].rectTransform.sizeDelta = veteran && veteranStar != null ? veteranStar.rect.size * 2f : originalSizes[i];
                }
            }
            bool compact = veteran || alwaysCompact || count > 3;
            for (int i = 0; i < stars.Length; i++) stars[i].gameObject.SetActive(compact ? i == 0 : i < count);
            if (overflowCount != null)
            {
                overflowCount.gameObject.SetActive(compact);
                overflowCount.text = compact ? count.ToString() : string.Empty;
            }
        }
    }
}
