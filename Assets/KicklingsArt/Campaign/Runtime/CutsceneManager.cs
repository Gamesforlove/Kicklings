using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace Invictus.Art.Campaign
{
    [System.Serializable]
    public class CutsceneAction
    {
        public enum ActionType { Dialogue, Move, Show, Hide, ChangeSprite, Wait, PlayAnimation, StopAnimation, Flip, Scale }
        public ActionType type = ActionType.Dialogue;

        // Target character: index into the CutsceneManager.characters list
        public int characterIndex = 0;

        // Dialogue
        [TextArea(2, 5)]
        public string dialogueText = "";

        // Move
        public Vector3 moveTarget;
        public float moveDuration = 0.6f;

        // Change sprite
        public Sprite newSprite;

        // Show/Hide: no extra fields (uses characterIndex)

        // Wait
        public float waitSeconds = 0.5f;

        // Animation
        public string animationName;

        // Flip
        public bool flipX = true;
        public bool flipY = false;

        // Scale
        public Vector3 targetScale = Vector3.one;
        public float scaleDuration = 0.3f;
    }

    public class CutsceneManager : MonoBehaviour
    {
        [Header("Scene pieces (drag & drop)")]
        [SerializeField] private List<GameObject> characters = new List<GameObject>();
        [SerializeField] private GameObject dialogBox;                 // root of UI box (enable/disable)
        [SerializeField] private GameObject doneIcon;                  // shows when line finished (sprite change indicator)
        [SerializeField] private GameObject arrowUI;                   // arrow that floats above speaker (must be UI RectTransform or world object)
        [SerializeField] private bool arrowIsUI = true;                // true => world->screen projection for UI arrow, false => arrow is world object and we set x directly
        [SerializeField] private float arrowYOffset = 80f;             // screen-space Y offset for arrow when arrowIsUI
        [SerializeField] private float arrowWorldY = 2f;               // world Y for arrow when arrowIsUI == false

        [Header("Text components (drag at least one)")]
        [SerializeField] private TMP_Text tmpText;
        [SerializeField] private float charsPerSecond = 45f;

        [Header("Sequence")]
        [SerializeField] private List<CutsceneAction> sequence = new List<CutsceneAction>();

        // runtime
        private Coroutine runningSequence;
        private Camera mainCamera;
        private bool isPlaying = false;

        private void Awake()
        {
            mainCamera = Camera.main;
            if (dialogBox != null)
                dialogBox.SetActive(false);
            if (arrowUI != null)
                arrowUI.SetActive(false);
            if (doneIcon != null)
                doneIcon.SetActive(false);

            // Stop all animators from auto-playing
            foreach (var c in characters)
            {
                if (c == null) continue;
                var anim = c.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.enabled = false;
                }
            }
        }

        // Public API
        public event Action CutsceneStarted;
        public event Action CutsceneEnded;
        public event Action CutsceneStopped;
        public void PlayCutscene()
        {
            if (isPlaying) return;
            runningSequence = StartCoroutine(RunSequence());
        }

        public void StopCutscene()
        {
            if (runningSequence != null)
                StopCoroutine(runningSequence);
            runningSequence = null;
            isPlaying = false;
            if (dialogBox != null) dialogBox.SetActive(false);
            if (arrowUI != null) arrowUI.SetActive(false);
            CutsceneStopped?.Invoke();
        }

        private IEnumerator RunSequence()
        {
            isPlaying = true;
            CutsceneStarted?.Invoke();
            for (int i = 0; i < sequence.Count; i++)
            {
                var a = sequence[i];
                switch (a.type)
                {
                    case CutsceneAction.ActionType.Dialogue:
                        yield return RunDialogue(a);
                        break;
                    case CutsceneAction.ActionType.Move:
                        yield return RunMove(a);
                        break;
                    case CutsceneAction.ActionType.Show:
                        RunShow(a);
                        break;
                    case CutsceneAction.ActionType.Hide:
                        RunHide(a);
                        break;
                    case CutsceneAction.ActionType.ChangeSprite:
                        RunChangeSprite(a);
                        break;
                    case CutsceneAction.ActionType.Wait:
                        yield return new WaitForSeconds(a.waitSeconds);
                        break;
                    case CutsceneAction.ActionType.PlayAnimation:
                        RunPlayAnimation(a);
                        break;
                    case CutsceneAction.ActionType.StopAnimation:
                        RunStopAnimation(a);
                        break;
                    case CutsceneAction.ActionType.Flip:
                        RunFlip(a);
                        break;
                    case CutsceneAction.ActionType.Scale:
                        yield return RunScale(a);
                        break;
                }
                yield return null;
            }

            // cleanup
            if (dialogBox != null) dialogBox.SetActive(false);
            if (arrowUI != null) arrowUI.SetActive(false);
            if (doneIcon != null) doneIcon.SetActive(false);

            CutsceneEnded?.Invoke();
            isPlaying = false;
            runningSequence = null;
        }

        // ========== Actions ==========
        private IEnumerator RunDialogue(CutsceneAction a)
        {
            // validate character index
            GameObject speaker = GetCharacterAt(a.characterIndex);
            if (dialogBox == null)
            {
#if UNITY_EDITOR
                Debug.LogWarning("DialogBox not assigned on CutsceneManager.");
#endif
                yield break;
            }

            dialogBox.SetActive(true);
            if (doneIcon != null) doneIcon.SetActive(false);
            if (arrowUI != null) arrowUI.SetActive(true);

            // position arrow over speaker
            UpdateArrowPosition(speaker);

            // Replace campaign data before cutscene text starts.
            string dialogueText = CampaignCutsceneContext.AddCampaignDataToText(a.dialogueText);
            yield return StartCoroutine(TypeText(dialogueText));

            // typing done => show done icon (if any)
            if (doneIcon != null) doneIcon.SetActive(true);

            // wait for user to press space to continue (space to hide)
            yield return WaitForSpaceToHide();

            dialogBox.SetActive(false);
            if (arrowUI != null) arrowUI.SetActive(false);
            if (doneIcon != null) doneIcon.SetActive(false);
        }

        private IEnumerator TypeText(string full)
        {
            SetText("");
            float delay = 1f / Mathf.Max(1f, charsPerSecond);
            int i = 0;
            bool skip = false;

            while (i < full.Length)
            {
                // check continuously this frame and next
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    skip = true;
                }

                if (skip)
                {
                    SetText(full);
                    yield break;
                }

                SetText(full.Substring(0, i + 1));
                i++;
                float t = 0f;
                while (t < delay)
                {
                    if (Input.GetKeyDown(KeyCode.Space))
                    {
                        skip = true;
                        break;
                    }
                    t += Time.deltaTime;
                    yield return null;
                }

                if (skip)
                {
                    SetText(full);
                    yield break;
                }
            }

            SetText(full);
        }


        private IEnumerator WaitForSpaceToHide()
        {
            // First space after typing shows doneIcon; we already show it. We want: if typing was finished by earlier jump, first press was consumed by jump.
            // Behavior requested: press space (if typing -> jumps), then shows done sprite. pressing space again hides the dialog and continues.
            // So here we wait until next space press.
            while (!Input.GetKeyDown(KeyCode.Space))
            {
                yield return null;
            }
            // consume any immediate presses that might have been used to jump earlier: wait for key up then wait for next down.
            yield return null;
            while (!Input.GetKeyDown(KeyCode.Space))
            {
                yield return null;
            }
            yield return null;
        }

        private IEnumerator RunMove(CutsceneAction a)
        {
            GameObject character = GetCharacterAt(a.characterIndex);
            if (character == null || a.moveTarget == null)
                yield break;

            Vector3 start = character.transform.position;
            Vector3 end = a.moveTarget;
            float t = 0f;
            float dur = Mathf.Max(0.0001f, a.moveDuration);
            while (t < dur)
            {
                t += Time.deltaTime;
                float p = t / dur;
                character.transform.position = Vector3.Lerp(start, end, p);
                yield return null;
            }
            character.transform.position = end;
        }

        private void RunShow(CutsceneAction a)
        {
            GameObject character = GetCharacterAt(a.characterIndex);
            if (character != null)
                character.SetActive(true);
        }

        private void RunHide(CutsceneAction a)
        {
            GameObject character = GetCharacterAt(a.characterIndex);
            if (character != null)
                character.SetActive(false);
        }

        private void RunChangeSprite(CutsceneAction a)
        {
            GameObject character = GetCharacterAt(a.characterIndex);
            if (character == null || a.newSprite == null) return;

            var sr = character.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sprite = a.newSprite;
                return;
            }

            // search children
            sr = character.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.sprite = a.newSprite;
        }

        private void RunPlayAnimation(CutsceneAction a)
        {
            GameObject character = GetCharacterAt(a.characterIndex);
            if (character == null || string.IsNullOrEmpty(a.animationName)) return;

            Animator anim = character.GetComponent<Animator>();
            if (anim == null)
            {
#if UNITY_EDITOR
                Debug.LogWarning($"Character {character.name} has no Animator.");
#endif
                return;
            }

            anim.enabled = true;
            anim.Play(a.animationName);
        }

        private void RunStopAnimation(CutsceneAction a)
        {
            GameObject character = GetCharacterAt(a.characterIndex);
            if (character == null) return;

            Animator anim = character.GetComponent<Animator>();
            if (anim == null)
            {
#if UNITY_EDITOR
                Debug.LogWarning($"Character {character.name} has no Animator.");
#endif
                return;
            }

            anim.enabled = false;
        }


        // ========== small helpers ==========
        private GameObject GetCharacterAt(int index)
        {
            if (characters == null || index < 0 || index >= characters.Count) return null;
            return characters[index];
        }

        private void UpdateArrowPosition(GameObject speaker)
        {
            if (arrowUI == null || speaker == null) return;

            if (arrowIsUI)
            {
                // arrowUI should be a RectTransform under a Screen Space canvas (Overlay or Camera)
                RectTransform rt = arrowUI.GetComponent<RectTransform>();
                if (rt == null) return;
                Vector3 worldPos = speaker.transform.position;
                if (mainCamera == null) mainCamera = Camera.main;
                Vector3 screen = mainCamera.WorldToScreenPoint(worldPos);
                rt.position = new Vector3(screen.x, screen.y + arrowYOffset, rt.position.z);
            }
            else
            {
                // world arrow: align x of arrow to speaker
                Vector3 aPos = arrowUI.transform.position;
                Vector3 sPos = speaker.transform.position;
                arrowUI.transform.position = new Vector3(sPos.x, arrowWorldY, aPos.z);
            }
        }

        private void SetText(string s)
        {
            if (tmpText != null)
            {
                tmpText.text = s;
                return;
            }
        }

        // Editor-friendly utilities
        public void AddDialogueLine(string text = "New line", int characterIndex = 0)
        {
            var a = new CutsceneAction();
            a.type = CutsceneAction.ActionType.Dialogue;
            a.dialogueText = text;
            a.characterIndex = characterIndex;
            sequence.Add(a);
        }

        private void RunFlip(CutsceneAction a)
        {
            GameObject character = GetCharacterAt(a.characterIndex);
            if (character == null) return;

            Vector3 scale = character.transform.localScale;

            if (a.flipX)
                scale.x *= -1f;

            if (a.flipY)
                scale.y *= -1f;

            character.transform.localScale = scale;
        }

        private IEnumerator RunScale(CutsceneAction a)
        {
            GameObject character = GetCharacterAt(a.characterIndex);
            if (character == null)
                yield break;

            Transform t = character.transform;

            Vector3 start = t.localScale;
            Vector3 end = a.targetScale;

            float dur = Mathf.Max(0.0001f, a.scaleDuration);
            float time = 0f;

            while (time < dur)
            {
                time += Time.deltaTime;
                float p = time / dur;
                t.localScale = Vector3.Lerp(start, end, p);
                yield return null;
            }

            t.localScale = end;
        }


        // Expose sequence for custom editor and other scripts
        public List<CutsceneAction> Sequence => sequence;
        public List<GameObject> Characters => characters;
    }
}
