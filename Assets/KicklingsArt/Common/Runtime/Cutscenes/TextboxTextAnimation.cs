using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

[RequireComponent(typeof(TMP_Text))]
[RequireComponent(typeof(AudioSource))]

public class TextboxTextAnimation : MonoBehaviour
{
    //TYPEWRITER EFFECT SETTINGS VARIABLES-------
    [SerializeField] private float charactersPerSecond = 20;
    [SerializeField] private float punctuationDelaySetting = 0.5f;
    [SerializeField] private AudioClip showCharacterSFX;
    [SerializeField] float basePitch = 1;
    [SerializeField] float pitchVariance = 0.05f;

    private TMP_Text textbox;
    private TMP_Text nameplateDisplay;
    private Coroutine advanceText;
    private WaitForSeconds delay;
    private WaitForSeconds punctuationDelay;
    private int currentVisibleCharacterIndex;
    private int currentLineIndex = 0;
    private AudioSource audioSource;

    //SKIP TEXT FUNCTIONALITY VARIABLES-----------
    public bool isSkipping { get; private set; }
    private WaitForSeconds skipDelay;

    //TEXT EVENT FUNCTIONALITY VARIABLES----------
    private WaitForSeconds textboxEventDelay;
    [SerializeField] [Range(0.1f, 0.5f)] private float sendFinishedDelay = 0.25f;

    public static event Action TextFinished;
    public static event Action<char> CharacterRevealed;
    public static event Action<AnimationClip[]> TextboxOpened;
    public static event Action<int, AnimationClip[]> DialogueAnimationsRequested;
    public static event Action<int> TextboxClosed;

    //TESTING VARIABLES HERE - REMOVE LATER!
    [SerializeField] private string testText;

    [SerializeField] private List<string> dialogueSequence = new List<string>();
    [SerializeField] private GameObject nameplateText;
    [SerializeField] private Image nameplate;
    [SerializeField] private GameObject UITextbox;
    [SerializeField] private float textboxTransitionDuration;
    [SerializeField] private float textboxTransitionScale;
    [SerializeField] private GameObject nextButton;

    private TextboxTransition textboxTransition;
    private bool readyToDisplayNextLine = true;
    private bool textboxReadyToClose = false;
    private bool isPresentingDialogue;
    private bool applicationFocused;
    private bool applicationPaused;
    private bool waitingForInputRelease = true;
    private int inputReadyFrame;
    private bool dialogueRefreshPending;
    private int dialogueRefreshFrame;
    private int currentExecutionToken;
    private string dialogueLabelContainer;
    private AnimationClip[] dialogueAnimationContainer;
    private Color nameplateColorContainer;
    private CutsceneDialogueVoice dialogueVoiceContainer;
    private int cutsceneSequenceIndex = 0;

    //scaling
    private Vector3 startScale = new Vector3(0, 0, 0);
    private Vector3 endScale = Vector3.one;
    private float scaleDuration = 1.0f;
    private float elapsedScaleTime = 0;
    [SerializeField] private AnimationCurve scaleCurve;

    private string specialVariableReplacedText;

    private bool HasActiveWindow => applicationFocused && !applicationPaused && Application.isFocused;
    private bool IsDialogueSuspended => !HasActiveWindow || dialogueRefreshPending;

    public bool CanReceiveInput
    {
        get
        {
            if (!isActiveAndEnabled || !isPresentingDialogue || IsDialogueSuspended ||
                waitingForInputRelease || Time.frameCount < inputReadyFrame)
                return false;

            var builder = CutsceneBuilder.ActiveInstance;
            return builder != null && builder.CanAcceptDialogueInput(currentExecutionToken);
        }
    }

    private void Awake()
    {
        textbox = GetComponent<TMP_Text>();
        audioSource = GetComponent<AudioSource>();
        textboxTransition = UITextbox.GetComponent<TextboxTransition>();
        nameplateDisplay = nameplateText.GetComponent<TMP_Text>();
        delay = new WaitForSeconds(1f / Mathf.Max(1f, charactersPerSecond));
        punctuationDelay = new WaitForSeconds(punctuationDelaySetting);
        textboxEventDelay = new WaitForSeconds(sendFinishedDelay);
    }

    private void OnEnable()
    {
        applicationFocused = Application.isFocused;
        RequireFreshInput();
        CutsceneBuilder.ExecuteDialogue += SetText;
    }

    private void OnDisable()
    {
        CutsceneBuilder.ExecuteDialogue -= SetText;
        StopAllCoroutines();
        if (textboxTransition != null)
            textboxTransition.CancelTransition();
        RequireFreshInput();
        advanceText = null;
        isPresentingDialogue = false;
        dialogueRefreshPending = false;
        readyToDisplayNextLine = true;
        currentLineIndex = 0;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        applicationFocused = hasFocus;
        HandleWindowStateChange();
    }

    private void OnApplicationPause(bool isPaused)
    {
        applicationPaused = isPaused;
        HandleWindowStateChange();
    }

    private void HandleWindowStateChange()
    {
        RequireFreshInput();
        if (!isPresentingDialogue)
            return;

        dialogueRefreshPending = true;
        // Let the window and its canvases settle for a frame after focus returns.
        dialogueRefreshFrame = Time.frameCount + 1;
    }

    private void RequireFreshInput()
    {
        waitingForInputRelease = true;
    }

    private void Update()
    {
        if (!HasActiveWindow)
        {
            HandleWindowStateChange();
            return;
        }

        if (!dialogueRefreshPending && waitingForInputRelease && !Input.anyKey && !Input.anyKeyDown)
        {
            waitingForInputRelease = false;
            // Keep the neutral frame blocked, regardless of callback or coroutine order.
            inputReadyFrame = Time.frameCount + 1;
        }
    }

    private void LateUpdate()
    {
        if (!dialogueRefreshPending || !HasActiveWindow || Time.frameCount < dialogueRefreshFrame)
            return;

        if (isPresentingDialogue)
        {
            // Rebuild the visible line and name using the restored canvas without reopening the dialogue.
            textbox.maxVisibleCharacters = readyToDisplayNextLine ? int.MaxValue : currentVisibleCharacterIndex;
            textbox.SetAllDirty();
            nameplateDisplay.SetAllDirty();
            Canvas.ForceUpdateCanvases();
        }

        dialogueRefreshPending = false;
    }

    public void SetText(
        int executionToken,
        List<string> continuousDialogue,
        string dialogueLabel,
        AnimationClip[] dialogueAnimations,
        Color nameplateBG,
        CutsceneDialogueVoice dialogueVoice)
    {
        if (advanceText != null)
            StopCoroutine(advanceText);
        if (executionToken != currentExecutionToken)
            currentLineIndex = 0;
        currentExecutionToken = executionToken;
        dialogueSequence = continuousDialogue;
        dialogueLabelContainer = dialogueLabel;
        dialogueAnimationContainer = dialogueAnimations;
        nameplateColorContainer = nameplateBG;
        dialogueVoiceContainer = dialogueVoice;
        isSkipping = false;
        readyToDisplayNextLine = false;
        nextButton.SetActive(false);

        if (continuousDialogue == null || continuousDialogue.Count == 0)
        {
            isPresentingDialogue = false;
            currentLineIndex = 0;
            textbox.text = string.Empty;
            advanceText = StartCoroutine(CloseEmptyDialogue(executionToken));
            return;
        }

        currentLineIndex = Mathf.Clamp(currentLineIndex, 0, continuousDialogue.Count - 1);
        isPresentingDialogue = true;
        var builder = CutsceneBuilder.ActiveInstance;
        var line = continuousDialogue[currentLineIndex] ?? string.Empty;
        textbox.text = builder != null ? builder.FormatDialogue(line) : line;
        nameplate.color = nameplateColorContainer;
        nameplateDisplay.text = builder != null ? builder.FormatDialogue(dialogueLabel) : dialogueLabel;
        textbox.maxVisibleCharacters = 0;
        currentVisibleCharacterIndex = 0;
        // Parse the new line before accessing characterInfo, including on a fresh textbox.
        textbox.ForceMeshUpdate();
        StartCoroutine(textboxTransition.ScaleUp(textboxTransitionDuration, textboxTransitionScale));
        DialogueAnimationsRequested?.Invoke(executionToken, dialogueAnimations);
        TextboxOpened?.Invoke(dialogueAnimations);
        advanceText = StartCoroutine(Typewriter());
    }

    private IEnumerator CloseEmptyDialogue(int executionToken)
    {
        yield return null;
        if (currentExecutionToken != executionToken)
            yield break;
        advanceText = null;
        readyToDisplayNextLine = true;
        TextboxClosed?.Invoke(executionToken);
    }

    private IEnumerator Typewriter()
    {
        while (true)
        {
            while (IsDialogueSuspended)
                yield return null;

            var textInfo = textbox.textInfo;
            if (currentVisibleCharacterIndex >= textInfo.characterCount)
                break;

            var character = textInfo.characterInfo[currentVisibleCharacterIndex].character;
            currentVisibleCharacterIndex++;
            textbox.maxVisibleCharacters = currentVisibleCharacterIndex;
            CharacterRevealed?.Invoke(character);

            var voiceClip = dialogueVoiceContainer.UseTextboxDefaults
                ? showCharacterSFX : dialogueVoiceContainer.Clip;
            if (voiceClip != null && !char.IsWhiteSpace(character))
            {
                var voicePitch = dialogueVoiceContainer.UseTextboxDefaults
                    ? basePitch : dialogueVoiceContainer.Pitch;
                audioSource.pitch = Random.Range(voicePitch - pitchVariance, voicePitch + pitchVariance);
                audioSource.PlayOneShot(voiceClip, 0.5f);
            }

            if (currentVisibleCharacterIndex < textInfo.characterCount)
            {
                var punctuation = character == '?' || character == '.' || character == ',' ||
                    character == ';' || character == ':' || character == '!' || character == '-';
                yield return punctuation ? punctuationDelay : delay;
            }
        }

        yield return textboxEventDelay;
        while (IsDialogueSuspended)
            yield return null;

        advanceText = null;
        readyToDisplayNextLine = true;
        nextButton.SetActive(true);
        TextFinished?.Invoke();
    }

    private void SkipText()
    {
        if (isSkipping || readyToDisplayNextLine)
            return;
        isSkipping = true;
        if (advanceText != null)
            StopCoroutine(advanceText);
        advanceText = null;
        currentVisibleCharacterIndex = textbox.textInfo.characterCount;
        textbox.maxVisibleCharacters = currentVisibleCharacterIndex;
        readyToDisplayNextLine = true;
        nextButton.SetActive(true);
        TextFinished?.Invoke();
    }

    public void ReceivedInputCallback()
    {
        if (!CanReceiveInput)
            return;
        if (!readyToDisplayNextLine)
        {
            SkipText();
            return;
        }
        if (currentLineIndex < dialogueSequence.Count - 1)
        {
            currentLineIndex++;
            SetText(currentExecutionToken, dialogueSequence, dialogueLabelContainer,
                dialogueAnimationContainer, nameplateColorContainer, dialogueVoiceContainer);
            return;
        }

        isPresentingDialogue = false;
        StopAllCoroutines();
        advanceText = null;
        StartCoroutine(textboxTransition.ScaleDown(textboxTransitionDuration, 0, UITextbox));
        currentLineIndex = 0;
        TextboxClosed?.Invoke(currentExecutionToken);
    }
}
