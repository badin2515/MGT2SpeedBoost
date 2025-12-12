using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace MGT2SpeedBoost.Patches
{
    /// <summary>
    /// Patches GUI_Main to add a 4th speed button (5x speed)
    /// </summary>
    [HarmonyPatch(typeof(GUI_Main))]
    public class Patch_GUI_Main_SpeedButton
    {
        private static GameObject speedButton5x;
        private static GameObject speedButton10x;
        private static GameObject speedHighlight5x; // Highlight image for 5x button
        private static GameObject speedHighlight10x; // Highlight image for 10x button
        private static bool buttonCreated = false;
        private static bool shiftApplied = false;
        private static bool targetPositionsSet = false;
        private static bool enforcementComplete = false;
        private static bool isSpeed5x = false; // Track if we're at 5x speed
        private static bool isSpeed10x = false; // Track if we're at 10x speed
        private static float shiftDelayTimer = 0f;
        private static float shiftDelayDuration = 0f; // No delay, apply immediately
        private static float enforcementDuration = 5.0f; // Only enforce for 5 seconds then stop
        private static float enforcementTimer = 0f;
        private static GUI_Main cachedGuiMain;

        // Store original positions to calculate proper shift
        private static float shiftAmount = 80f; // Adjusted for 2 new buttons
        
        // Target positions (absolute) - set after first frame
        private static float targetPauseX;
        private static float targetNormalX;
        private static float targetFastX;
        private static float targetCanvasTimeX;
        private static float target5xButtonX;
        private static float target10xButtonX;

        /// <summary>
        /// After Start, create the 5x speed button
        /// </summary>
        [HarmonyPatch("Start")]
        [HarmonyPostfix]
        public static void Start_Postfix(GUI_Main __instance)
        {
            // Reset all flags on each Start (handles both initial load and game reload)
            if (buttonCreated)
            {
                // Destroy old buttons if they exist (highlights are children, get destroyed automatically)
                if (speedButton5x != null)
                {
                    Object.Destroy(speedButton5x);
                    speedButton5x = null;
                }
                if (speedButton10x != null)
                {
                    Object.Destroy(speedButton10x);
                    speedButton10x = null;
                }
                speedHighlight5x = null;
                speedHighlight10x = null;
            }
            
            // Reset all timing/state variables
            buttonCreated = false;
            shiftApplied = false;
            targetPositionsSet = false; // Reset target positions calculation
            enforcementComplete = false;
            isSpeed5x = false;
            isSpeed10x = false;
            shiftDelayTimer = 0f;
            enforcementTimer = 0f;
            
            cachedGuiMain = __instance;
            CreateSpeedButtons(__instance);
            buttonCreated = true;
            
            // Apply enforce positions immediately
            EnforcePositions(__instance);
            shiftApplied = true;
            
            Plugin.Logger.LogInfo("5x and 10x speed buttons created successfully! Shift applied immediately.");
        }

        /// <summary>
        /// Update patch to check for F9/F10 keys and apply continuous position enforcement
        /// </summary>
        [HarmonyPatch("Update")]
        [HarmonyPostfix]
        public static void Update_Postfix(GUI_Main __instance)
        {
            // Handle F9 key for 5x speed
            if (Input.GetKeyDown(KeyCode.F9))
            {
                __instance.BUTTON_GameSpeed(5f);
                Plugin.Logger.LogInfo("F9 pressed: Game speed set to 5x");
            }
            
            // Handle F10 key for 10x speed
            if (Input.GetKeyDown(KeyCode.F10))
            {
                __instance.BUTTON_GameSpeed(10f);
                Plugin.Logger.LogInfo("F10 pressed: Game speed set to 10x");
            }

            // Detection Phase: Update flags based on actual game speed (Time.timeScale)
            // Only update when running to capture the "active" speed
            if (Time.timeScale > 0.1f)
            {
                if (Time.timeScale >= 9.9f)
                {
                    isSpeed10x = true;
                    isSpeed5x = false;
                }
                else if (Time.timeScale >= 4.9f)
                {
                    isSpeed5x = true;
                    isSpeed10x = false;
                }
                // Removed aggressive else block to prevent disabling flags during frame updates
                // We rely on BUTTON_GameSpeed_Prefix to clear flags when user explicitly clicks 1x/Pause
            }

            // Continuously enforce positions for a limited time
            if (buttonCreated && !enforcementComplete)
            {
                // Apply position enforcement every frame
                EnforcePositions(__instance);
                enforcementTimer += Time.deltaTime;
                
                // Stop enforcing after duration to reduce overhead
                if (enforcementTimer >= enforcementDuration)
                {
                    enforcementComplete = true;
                    Plugin.Logger.LogInfo("Position enforcement complete. UI shift locked in.");
                }
            }
            
            // Visualization Phase: Manage highlights based on flags
            if (buttonCreated)
            {
                // If game is Paused (Pause highlight active), hide our highlights but DON'T reset flags
                bool isPaused = __instance.uiObjects[12].activeSelf;

                // 5x highlight
                if (speedHighlight5x != null)
                {
                    if (isSpeed5x && !isPaused)
                    {
                        if (!speedHighlight5x.activeSelf)
                            speedHighlight5x.SetActive(true);
                        // Ensure game's fast highlight is off
                        if (__instance.uiObjects[14].activeSelf)
                            __instance.uiObjects[14].SetActive(false);
                    }
                    else
                    {
                        if (speedHighlight5x.activeSelf)
                            speedHighlight5x.SetActive(false);
                    }
                }
                
                // 10x highlight
                if (speedHighlight10x != null)
                {
                    if (isSpeed10x && !isPaused)
                    {
                        if (!speedHighlight10x.activeSelf)
                            speedHighlight10x.SetActive(true);
                        // Ensure game's fast highlight is off
                        if (__instance.uiObjects[14].activeSelf)
                            __instance.uiObjects[14].SetActive(false);
                    }
                    else
                    {
                        if (speedHighlight10x.activeSelf)
                            speedHighlight10x.SetActive(false);
                    }
                }
            }
        }

        /// <summary>
        /// EnforcePositions - set absolute positions every frame
        /// </summary>
        private static void EnforcePositions(GUI_Main guiMain)
        {
            GameObject fastButton = guiMain.uiObjects[205];
            GameObject normalButton = guiMain.uiObjects[204];
            GameObject pauseButton = guiMain.uiObjects[203];

            if (fastButton == null || normalButton == null || pauseButton == null)
                return;

            // Calculate target positions on first call
            if (!targetPositionsSet)
            {
                RectTransform pauseRect = pauseButton.GetComponent<RectTransform>();
                RectTransform normalRect = normalButton.GetComponent<RectTransform>();
                RectTransform fastRect = fastButton.GetComponent<RectTransform>();
                
                targetPauseX = pauseRect.localPosition.x - shiftAmount;
                targetNormalX = normalRect.localPosition.x - shiftAmount;
                targetFastX = fastRect.localPosition.x - shiftAmount;
                
                // 5x button after fast, 10x button after 5x
                float buttonWidth = fastRect.sizeDelta.x;
                target5xButtonX = fastRect.localPosition.x + buttonWidth + 5f - shiftAmount;
                target10xButtonX = fastRect.localPosition.x + (buttonWidth + 5f) * 2 - shiftAmount;
                
                // Find Canvas_Time target
                if (pauseButton.transform.parent != null)
                {
                    foreach (Transform child in pauseButton.transform.parent)
                    {
                        if (child.name.Contains("Canvas_Time"))
                        {
                            targetCanvasTimeX = child.localPosition.x - shiftAmount;
                            break;
                        }
                    }
                }
                
                targetPositionsSet = true;
                Plugin.Logger.LogInfo($"Target positions calculated: Pause={targetPauseX}, Normal={targetNormalX}, Fast={targetFastX}, 5x={target5xButtonX}, 10x={target10xButtonX}");
            }
            
            // Enforce positions every frame
            SetLocalPositionX(pauseButton, targetPauseX);
            SetLocalPositionX(normalButton, targetNormalX);
            SetLocalPositionX(fastButton, targetFastX);
            
            // Enforce Canvas_Time and its child Line
            if (pauseButton.transform.parent != null)
            {
                foreach (Transform child in pauseButton.transform.parent)
                {
                    if (child.name.Contains("Canvas_Time"))
                    {
                        SetLocalPositionX(child.gameObject, targetCanvasTimeX);
                        
                        // Enforce Line child 4 position inside TimeFillBG
                        Transform timeFillBG = child.Find("TimeFillBG");
                        if (timeFillBG != null && timeFillBG.childCount > 4)
                        {
                            // Get Line at index 4 (0-indexed, so child 4 is the 5th child)
                            Transform lineChild4 = timeFillBG.GetChild(4);
                            if (lineChild4 != null && lineChild4.name == "Line")
                            {
                                RectTransform lineRect = lineChild4.GetComponent<RectTransform>();
                                if (lineRect != null)
                                {
                                    // Set to user-specified position (shifted right to avoid overlap with 10x button)
                                    lineRect.localPosition = new Vector3(276.4992f, 12.7f, 0f);
                                }
                            }
                        }
                        break;
                    }
                }
            }
            
            // Enforce 5x and 10x button positions (highlights are children, move automatically)
            if (speedButton5x != null)
            {
                SetLocalPositionX(speedButton5x, target5xButtonX);
            }
            if (speedButton10x != null)
            {
                SetLocalPositionX(speedButton10x, target10xButtonX);
            }
        }
        
        private static void SetLocalPositionX(GameObject obj, float targetX)
        {
            if (obj == null) return;
            RectTransform rect = obj.GetComponent<RectTransform>();
            if (rect != null)
            {
                Vector3 pos = rect.localPosition;
                pos.x = targetX;
                rect.localPosition = pos;
            }
        }

        /// <summary>
        /// Apply the shift to all speed buttons and Canvas_Time (legacy, kept for reference)
        /// </summary>
        private static void ApplyShift(GUI_Main guiMain)
        {
            GameObject fastButton = guiMain.uiObjects[205];
            GameObject normalButton = guiMain.uiObjects[204];
            GameObject pauseButton = guiMain.uiObjects[203];

            if (fastButton == null || normalButton == null || pauseButton == null)
            {
                Plugin.Logger.LogError("Could not find speed buttons for shifting");
                return;
            }

            // Shift speed buttons
            ShiftButton(pauseButton, shiftAmount);
            ShiftButton(normalButton, shiftAmount);
            ShiftButton(fastButton, shiftAmount);

            // Find and shift Canvas_Time
            if (pauseButton.transform.parent != null)
            {
                Transform guiLeisteUnten = pauseButton.transform.parent;
                
                foreach (Transform child in guiLeisteUnten)
                {
                    if (child.name.Contains("Canvas_Time"))
                    {
                        ShiftButton(child.gameObject, shiftAmount);
                        break;
                    }
                }
            }

            // Also reposition the 5x button to be after the shifted fast button
            if (speedButton5x != null)
            {
                RectTransform fastRect = fastButton.GetComponent<RectTransform>();
                RectTransform newRect = speedButton5x.GetComponent<RectTransform>();
                
                if (fastRect != null && newRect != null)
                {
                    Vector2 newPos = fastRect.anchoredPosition;
                    newPos.x += fastRect.sizeDelta.x + 5f;
                    newRect.anchoredPosition = newPos;
                    Plugin.Logger.LogInfo($"Repositioned 5x button to: {newPos}");
                }
            }
        }

        /// <summary>
        /// Create the 5x and 10x speed buttons by duplicating the Fast button
        /// </summary>
        private static void CreateSpeedButtons(GUI_Main guiMain)
        {
            // uiObjects[205] is the Fast button (3x speed)
            GameObject fastButton = guiMain.uiObjects[205];

            if (fastButton == null)
            {
                // Fallback
                fastButton = guiMain.uiObjects[14];
                if (fastButton == null)
                {
                    Plugin.Logger.LogError("Could not find Fast button");
                    return;
                }
            }

            RectTransform originalRect = fastButton.GetComponent<RectTransform>();
            float buttonWidth = originalRect.sizeDelta.x;

            // ========== Create 5x Button ==========
            speedButton5x = Object.Instantiate(fastButton, fastButton.transform.parent);
            speedButton5x.name = "Button_Speed5x";
            speedButton5x.SetActive(true);

            RectTransform rect5x = speedButton5x.GetComponent<RectTransform>();
            Vector2 pos5x = originalRect.anchoredPosition;
            pos5x.x += buttonWidth + 5f;
            rect5x.anchoredPosition = pos5x;

            // Create text label for 5x
            CreateButtonText(speedButton5x, "5");

            Button btn5x = speedButton5x.GetComponent<Button>();
            if (btn5x != null)
            {
                btn5x.onClick.RemoveAllListeners();
                btn5x.onClick.AddListener(() => OnSpeedButton5xClicked(guiMain));
            }

            // Find highlight child for 5x
            Transform highlight5x = speedButton5x.transform.Find("Speed2");
            if (highlight5x != null)
            {
                speedHighlight5x = highlight5x.gameObject;
                speedHighlight5x.name = "Speed5x_Highlight";
                speedHighlight5x.SetActive(false);
            }

            Plugin.Logger.LogInfo($"5x speed button created at: {pos5x}");

            // ========== Create 10x Button ==========
            speedButton10x = Object.Instantiate(fastButton, fastButton.transform.parent);
            speedButton10x.name = "Button_Speed10x";
            speedButton10x.SetActive(true);

            RectTransform rect10x = speedButton10x.GetComponent<RectTransform>();
            Vector2 pos10x = originalRect.anchoredPosition;
            pos10x.x += (buttonWidth + 5f) * 2;
            rect10x.anchoredPosition = pos10x;

            // Create text label for 10x
            CreateButtonText(speedButton10x, "10");

            Button btn10x = speedButton10x.GetComponent<Button>();
            if (btn10x != null)
            {
                btn10x.onClick.RemoveAllListeners();
                btn10x.onClick.AddListener(() => OnSpeedButton10xClicked(guiMain));
            }

            // Find highlight child for 10x
            Transform highlight10x = speedButton10x.transform.Find("Speed2");
            if (highlight10x != null)
            {
                speedHighlight10x = highlight10x.gameObject;
                speedHighlight10x.name = "Speed10x_Highlight";
                speedHighlight10x.SetActive(false);
            }

            Plugin.Logger.LogInfo($"10x speed button created at: {pos10x}");
        }

        /// <summary>
        /// Create a text label in the center of a button
        /// </summary>
        private static void CreateButtonText(GameObject button, string text)
        {
            // Create new GameObject for text
            GameObject textObj = new GameObject("SpeedText");
            textObj.transform.SetParent(button.transform, false);
            
            // Add RectTransform and position at center
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0.5f, 0.5f);
            textRect.anchorMax = new Vector2(0.5f, 0.5f);
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.anchoredPosition = Vector2.zero;
            textRect.sizeDelta = new Vector2(40f, 20f);
            
            // Add Text component
            Text textComp = textObj.AddComponent<Text>();
            textComp.text = text;
            textComp.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            textComp.fontSize = 12;
            textComp.fontStyle = FontStyle.Bold;
            textComp.alignment = TextAnchor.MiddleCenter;
            textComp.color = Color.white;
            
            // Add outline for visibility
            Outline outline = textObj.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(1, -1);
            
            Plugin.Logger.LogInfo($"Created text '{text}' on button {button.name}");
        }

        private static void ShiftButton(GameObject obj, float amount)
        {
            if (obj == null) return;
            RectTransform rect = obj.GetComponent<RectTransform>();
            if (rect != null)
            {
                // Try using localPosition directly (more direct than anchoredPosition)
                Vector3 oldLocalPos = rect.localPosition;
                Vector3 localPos = rect.localPosition;
                localPos.x -= amount; // Move Left
                rect.localPosition = localPos;
                
                // Also set anchoredPosition for consistency
                Vector2 anchoredPos = rect.anchoredPosition;
                anchoredPos.x -= amount;
                rect.anchoredPosition = anchoredPos;
                
                // Force Unity to update
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                Canvas.ForceUpdateCanvases();
                
                Plugin.Logger.LogInfo($"Shifted {obj.name}: localPos {oldLocalPos.x} -> {localPos.x}");
            }
        }

        /// <summary>
        /// Called when 5x speed button is clicked
        /// </summary>
        private static void OnSpeedButton5xClicked(GUI_Main guiMain)
        {
            guiMain.BUTTON_GameSpeed(5f);
            Plugin.Logger.LogInfo("Game speed set to 5x");
        }
        
        /// <summary>
        /// Called when 10x speed button is clicked
        /// </summary>
        private static void OnSpeedButton10xClicked(GUI_Main guiMain)
        {
            guiMain.BUTTON_GameSpeed(10f);
            Plugin.Logger.LogInfo("Game speed set to 10x");
        }
        
        /// <summary>
        /// Patch BUTTON_GameSpeed to track when speed buttons are clicked
        /// </summary>
        [HarmonyPatch("BUTTON_GameSpeed")]
        [HarmonyPrefix]
        public static void BUTTON_GameSpeed_Prefix(float f)
        {
            // Reset all flags first
            isSpeed5x = false;
            isSpeed10x = false;
            
            // Set appropriate flag based on speed
            if (f >= 10f)
            {
                isSpeed10x = true;
            }
            else if (f >= 5f)
            {
                isSpeed5x = true;
            }
        }
    }
}
