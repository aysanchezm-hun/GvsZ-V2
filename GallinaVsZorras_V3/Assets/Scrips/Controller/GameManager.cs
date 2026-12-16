using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using LabSW.Core;
using LabSW.View;

namespace LabSW.Controller
{
    public enum GameMode
    {
        PvP,
        VsZorrasAI,
        VsGallinaAI
    }

    public class GameManager : MonoBehaviour
    {
        [SerializeField] private BoardView boardView;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private CameraEffects cameraEffects;
        [SerializeField] private int aiSearchDepth = 4;
        [SerializeField] private float aiThinkDelay = 0.35f;
        [SerializeField] private float moveAnimDuration = 0.16f;

        private Camera mainCamera;
        private BoardState boardState;
        private Team currentTurn = Team.Gallina;
        private GameState gameState = GameState.Playing;
        private GameMode currentMode = GameMode.VsZorrasAI;
        private bool isAIThinking = false;
        private bool enableScreenShake = true;

        private Vector2Int selectedTile = new Vector2Int(-1, -1);
        private List<Vector2Int> currentLegalMoves = new List<Vector2Int>();
        private string statusMessage = "";

        private readonly Stack<BoardState> boardHistory = new Stack<BoardState>();
        private readonly Stack<Team> turnHistory = new Stack<Team>();

        private BoardTheme[] availableThemes;
        private int selectedThemeIndex = 0;
        private bool showThemeMenu = false;
        private bool showAudioMenu = false;

        private void Start()
        {
            mainCamera = Camera.main;

            if (mainCamera != null && cameraEffects == null)
            {
                cameraEffects = mainCamera.GetComponent<CameraEffects>();
                if (cameraEffects == null)
                {
                    cameraEffects = mainCamera.gameObject.AddComponent<CameraEffects>();
                }
            }

            if (boardView == null)
            {
#if UNITY_2023_1_OR_NEWER
                boardView = Object.FindAnyObjectByType<BoardView>();
#else
                boardView = Object.FindObjectOfType<BoardView>();
#endif
            }

            if (audioManager == null)
            {
#if UNITY_2023_1_OR_NEWER
                audioManager = Object.FindAnyObjectByType<AudioManager>();
#else
                audioManager = Object.FindObjectOfType<AudioManager>();
#endif
                if (audioManager == null)
                {
                    GameObject audioObj = new GameObject("AudioManager");
                    audioManager = audioObj.AddComponent<AudioManager>();
                }
            }

            availableThemes = BoardTheme.GetDefaultThemes();
            InitializeGame();
        }

        public void InitializeGame()
        {
            StopAllCoroutines();
            isAIThinking = false;

            if (audioManager != null) audioManager.ResetDucking();
            if (cameraEffects != null) cameraEffects.ResetCamera();

            boardState = new BoardState();
            currentTurn = Team.Gallina;
            gameState = GameState.Playing;
            selectedTile = new Vector2Int(-1, -1);
            currentLegalMoves.Clear();

            boardHistory.Clear();
            turnHistory.Clear();

            if (boardView != null)
            {
                boardView.RenderBoard();
                boardView.ApplyTheme(availableThemes[selectedThemeIndex]);
                boardView.RenderPieces(boardState);
                boardView.ClearHighlights();
            }

            UpdateStatusMessage();
            CheckAndTriggerAITurn();
        }

        private void Update()
        {
            if (gameState == GameState.GameOver || isAIThinking || IsAITurn()) return;

            if (Input.GetMouseButtonDown(0))
            {
                if (IsPointerOverUI()) return;
                HandleMouseClick();
            }
        }

        private bool IsPointerOverUI()
        {
            Vector2 guiPos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

            if (guiPos.y <= 122f || guiPos.y >= Screen.height - 52f)
                return true;

            if (showThemeMenu && GetThemeMenuRect().Contains(guiPos))
                return true;

            if (showAudioMenu && GetAudioMenuRect().Contains(guiPos))
                return true;

            return false;
        }

        private Rect GetThemeMenuRect()
        {
            float menuWidth = 220f;
            float menuHeight = availableThemes.Length * 40f + 30f;
            float menuX = 290f;
            float menuY = Screen.height - 50f - menuHeight;
            return new Rect(menuX, menuY, menuWidth, menuHeight);
        }

        private Rect GetAudioMenuRect()
        {
            float menuWidth = 260f;
            float menuHeight = 195f;
            float menuX = 430f;
            float menuY = Screen.height - 50f - menuHeight;
            return new Rect(menuX, menuY, menuWidth, menuHeight);
        }

        private void HandleMouseClick()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null || boardView == null) return;

            Vector3 mouseWorld = mainCamera.ScreenToWorldPoint(Input.mousePosition);
            if (!boardView.WorldToGrid(mouseWorld, out Vector2Int clickedTile)) return;

            CellState cell = boardState.GetCell(clickedTile);

            if (selectedTile.x != -1 && currentLegalMoves.Contains(clickedTile))
            {
                CommitMove(selectedTile, clickedTile);
                return;
            }

            if (IsPieceBelongsToCurrentTurn(cell))
            {
                selectedTile = clickedTile;
                currentLegalMoves = MoveValidator.GetLegalDestinations(boardState, selectedTile);
                boardView.HighlightCells(currentLegalMoves);
                boardView.ShowSelectionGlow(selectedTile);
                if (audioManager != null) audioManager.PlaySelectSFX();
            }
            else
            {
                selectedTile = new Vector2Int(-1, -1);
                currentLegalMoves.Clear();
                boardView.ClearHighlights();
            }
        }

        private void CommitMove(Vector2Int from, Vector2Int to)
        {
            boardHistory.Push(boardState.Clone());
            turnHistory.Push(currentTurn);

            bool wasStarVisible = boardState.IsStarVisible;
            boardState.ExecuteMove(from.x, from.y, to.x, to.y);
            bool starJustAppeared = !wasStarVisible && boardState.IsStarVisible;

            boardView.AnimateMove(from, to, boardState, moveAnimDuration);
            boardView.ClearHighlights();
            selectedTile = new Vector2Int(-1, -1);
            currentLegalMoves.Clear();

            if (audioManager != null)
            {
                audioManager.PlayMoveSFX();
                if (starJustAppeared) audioManager.PlayStarRevealSFX();
            }

            if (starJustAppeared && enableScreenShake && cameraEffects != null)
            {
                cameraEffects.Shake(0.18f, 0.06f);
            }

            CheckWinConditions();
            if (gameState == GameState.Playing)
            {
                SwitchTurn();
            }
        }

        private bool IsAITurn()
        {
            return (currentMode == GameMode.VsZorrasAI && currentTurn == Team.Zorras) ||
                   (currentMode == GameMode.VsGallinaAI && currentTurn == Team.Gallina);
        }

        private void CheckAndTriggerAITurn()
        {
            if (gameState == GameState.Playing && IsAITurn())
            {
                StartCoroutine(ExecuteAITurnRoutine());
            }
        }

        private IEnumerator ExecuteAITurnRoutine()
        {
            isAIThinking = true;
            UpdateStatusMessage();

            yield return new WaitForSeconds(aiThinkDelay);

            AIMove bestMove = MinimaxAI.GetBestMove(boardState, currentTurn, aiSearchDepth);
            isAIThinking = false;

            if (bestMove.IsValid && gameState == GameState.Playing)
            {
                CommitMove(bestMove.From, bestMove.To);
            }
        }

        public void UndoMove()
        {
            if (boardHistory.Count == 0 || turnHistory.Count == 0) return;

            StopAllCoroutines();
            isAIThinking = false;
            if (cameraEffects != null) cameraEffects.ResetCamera();

            boardState = boardHistory.Pop();
            currentTurn = turnHistory.Pop();

            if (currentMode != GameMode.PvP && IsAITurn() && boardHistory.Count > 0)
            {
                boardState = boardHistory.Pop();
                currentTurn = turnHistory.Pop();
            }

            gameState = GameState.Playing;
            selectedTile = new Vector2Int(-1, -1);
            currentLegalMoves.Clear();

            if (boardView != null)
            {
                boardView.RenderPieces(boardState);
                boardView.ClearHighlights();
            }

            UpdateStatusMessage();
            CheckAndTriggerAITurn();
        }

        private bool IsPieceBelongsToCurrentTurn(CellState cell)
        {
            return (currentTurn == Team.Gallina && cell == CellState.Chicken) ||
                   (currentTurn == Team.Zorras && cell == CellState.Fox);
        }

        private void SwitchTurn()
        {
            currentTurn = (currentTurn == Team.Gallina) ? Team.Zorras : Team.Gallina;
            UpdateStatusMessage();

            if (!MoveValidator.HasAnyLegalMove(boardState, currentTurn))
            {
                gameState = GameState.GameOver;
                Team winner = (currentTurn == Team.Gallina) ? Team.Zorras : Team.Gallina;
                statusMessage = $"¡FIN DE PARTIDA! Ganador: {winner} (Sin movimientos válidos)";
                if (audioManager != null) audioManager.PlayWinSFX();
                if (enableScreenShake && cameraEffects != null) cameraEffects.Shake(0.28f, 0.12f);
                return;
            }

            CheckAndTriggerAITurn();
        }

        private void UpdateStatusMessage()
        {
            string turnLabel = (currentTurn == Team.Gallina) ? "Gallina (Círculo)" : "Zorras (Triángulos)";
            string aiNote = isAIThinking ? " [Pensando IA...]" : "";
            statusMessage = $"Turno: {turnLabel}{aiNote} | Jugadas: {boardHistory.Count}";
        }

        private void CheckWinConditions()
        {
            Vector2Int chickenPos = boardState.GetChickenPosition();

            if (boardState.IsStarVisible && chickenPos == boardState.StarTargetCell)
            {
                gameState = GameState.GameOver;
                statusMessage = "¡VICTORIA DE LA GALLINA! ⭐ Ha alcanzado la Estrella Dorada.";
                if (audioManager != null) audioManager.PlayWinSFX();
                if (enableScreenShake && cameraEffects != null) cameraEffects.Shake(0.28f, 0.12f);
            }
        }

        private void SetGameMode(GameMode newMode)
        {
            if (currentMode == newMode) return;
            currentMode = newMode;
            if (audioManager != null) audioManager.PlayUIClickSFX();
            InitializeGame();
        }

        private void OnGUI()
        {
            GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 17,
                alignment = TextAnchor.MiddleCenter
            };
            boxStyle.normal.textColor = Color.white;
            GUI.Box(new Rect(10, 10, Screen.width - 20, 45), statusMessage, boxStyle);

            string modeTitle = currentMode switch
            {
                GameMode.PvP => "Modo: 2 Jugadores",
                GameMode.VsZorrasAI => "Modo: Tú (Gallina) vs IA",
                GameMode.VsGallinaAI => "Modo: Tú (Zorras) vs IA",
                _ => "Modo"
            };
            GUI.Label(new Rect(12, 62, 220, 24), $"<b>{modeTitle}</b>");

            if (GUI.Button(new Rect(10, 88, 125, 28), "2 Jugadores")) SetGameMode(GameMode.PvP);
            if (GUI.Button(new Rect(140, 88, 130, 28), "Vs Zorras IA")) SetGameMode(GameMode.VsZorrasAI);
            if (GUI.Button(new Rect(275, 88, 135, 28), "Vs Gallina IA")) SetGameMode(GameMode.VsGallinaAI);

            if (GUI.Button(new Rect(10, Screen.height - 45, 120, 35), "🔄 Reiniciar"))
            {
                if (audioManager != null) audioManager.PlayUIClickSFX();
                InitializeGame();
            }

            GUI.enabled = boardHistory.Count > 0;
            if (GUI.Button(new Rect(140, Screen.height - 45, 140, 35), "⏪ Deshacer"))
            {
                if (audioManager != null) audioManager.PlayUIClickSFX();
                UndoMove();
            }
            GUI.enabled = true;

            if (GUI.Button(new Rect(290, Screen.height - 45, 130, 35), "🎨 Temas"))
            {
                if (audioManager != null) audioManager.PlayUIClickSFX();
                showThemeMenu = !showThemeMenu;
                if (showThemeMenu) showAudioMenu = false;
            }

            if (GUI.Button(new Rect(430, Screen.height - 45, 120, 35), "🔊 Audio"))
            {
                if (audioManager != null) audioManager.PlayUIClickSFX();
                showAudioMenu = !showAudioMenu;
                if (showAudioMenu) showThemeMenu = false;
            }

            string shakeLabel = enableScreenShake ? "📳 Shake: ON" : "📳 Shake: OFF";
            if (GUI.Button(new Rect(560, Screen.height - 45, 125, 35), shakeLabel))
            {
                if (audioManager != null) audioManager.PlayUIClickSFX();
                enableScreenShake = !enableScreenShake;
            }

            if (showThemeMenu)
            {
                Rect r = GetThemeMenuRect();
                GUI.Box(r, "<b>Selecciona Tema</b>");

                for (int i = 0; i < availableThemes.Length; i++)
                {
                    string btnLabel = (i == selectedThemeIndex) ? $"✓ {availableThemes[i].Name}" : availableThemes[i].Name;

                    if (GUI.Button(new Rect(r.x + 10, r.y + 30 + (i * 38), r.width - 20, 32), btnLabel))
                    {
                        if (audioManager != null) audioManager.PlayUIClickSFX();
                        selectedThemeIndex = i;
                        boardView.ApplyTheme(availableThemes[selectedThemeIndex]);
                    }
                }
            }

            if (showAudioMenu && audioManager != null)
            {
                Rect r = GetAudioMenuRect();
                GUI.Box(r, "<b>Mezcla de Audio (dB)</b>");

                GUI.Label(new Rect(r.x + 12, r.y + 32, 100, 22), "Maestro");
                float newMaster = GUI.HorizontalSlider(new Rect(r.x + 105, r.y + 37, 140, 20), audioManager.GetMasterVolume(), 0f, 1f);
                if (!Mathf.Approximately(newMaster, audioManager.GetMasterVolume())) audioManager.SetMasterVolume(newMaster);

                GUI.Label(new Rect(r.x + 12, r.y + 70, 100, 22), "Música");
                float newMusic = GUI.HorizontalSlider(new Rect(r.x + 105, r.y + 75, 140, 20), audioManager.GetMusicVolume(), 0f, 1f);
                if (!Mathf.Approximately(newMusic, audioManager.GetMusicVolume())) audioManager.SetMusicVolume(newMusic);

                GUI.Label(new Rect(r.x + 12, r.y + 108, 100, 22), "Efectos SFX");
                float newSfx = GUI.HorizontalSlider(new Rect(r.x + 105, r.y + 113, 140, 20), audioManager.GetSFXVolume(), 0f, 1f);
                if (!Mathf.Approximately(newSfx, audioManager.GetSFXVolume())) audioManager.SetSFXVolume(newSfx);

                GUI.Label(new Rect(r.x + 12, r.y + 146, 100, 22), "Interfaz UI");
                float newUi = GUI.HorizontalSlider(new Rect(r.x + 105, r.y + 151, 140, 20), audioManager.GetUIVolume(), 0f, 1f);
                if (!Mathf.Approximately(newUi, audioManager.GetUIVolume())) audioManager.SetUIVolume(newUi);
            }
        }
    }
}