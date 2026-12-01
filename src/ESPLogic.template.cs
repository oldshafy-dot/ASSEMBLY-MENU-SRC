using System;
using System.Collections;
using COW;
using COW.GamePlay;
using UnityEngine;

namespace ProjectEspPatch
{
    public static class Logic
    {
        private const int EspMaster = 1;
        private const int EspBox = 2;
        private const int EspTracer = 4;
        private const int EspHealth = 8;
        private const int EspName = 16;
        private const int EspDistance = 32;
        private const int EspFov = 64;
        private const int EspMask = 127;

        private const int StateInitialized = 128;
        private const int StateThreeFinger = 256;
        private const int StateDragging = 512;
        private const int TabShift = 10;
        private const int TabMask = 3072;
        private const int TapShift = 12;
        private const int TapMask = 28672;
        private const int AimEnabled = 32768;
        private const int AimModeShift = 16;
        private const int AimModeMask = 196608;
        private const int NoRecoil = 262144;
        private const int HeadRateShift = 19;
        private const int HeadRateMask = 3670016;
        private const int AimSystemEnabled = 4194304;
        private const int AimSystemHead = 8388608;
        private const int AimActionSilentToggle = 1;
        private const int AimActionSystemToggle = 2;
        private const int AimActionSilentTarget = 3;
        private const int AimActionHeadRate = 4;
        private const int AimActionFov = 5;
        private const int AimActionSystemTarget = 6;
        private const int AimActionNoRecoil = 7;
        private const int AuxFastParachute = 1;
        private const int AuxSpeedRunning = 2;
        private const int AuxSpeedRunningApplied = 4;
        private const int AuxMask = 7;
        private const int AuxTickShift = 3;
        private const float AuxStateMarker = 1000000f;
        private const ulong SpeedRunningKey = 4995421289296778564UL;
        private const int DefaultAimState = AimEnabled | (2 << AimModeShift)
            | (3 << HeadRateShift);

        public static bool Bootstrap(Player self)
        {
            if (self == null)
            {
                return false;
            }
            bool stealthState;
            try
            {
                stealthState = self.IsInStealth();
                GameObject driver = GameObject.Find("__esp_driver");
                bool createdDriver = false;
                if (driver == null)
                {
                    Camera camera = Camera.main;
                    Transform legacyFov = camera == null
                        ? null
                        : camera.transform.Find("__esp_fov");
                    if (legacyFov != null)
                    {
                        UnityEngine.Object.Destroy(legacyFov.gameObject);
                    }
                    driver = new GameObject("__esp_driver");
                    createdDriver = true;
                }

                Component component = driver.GetComponent(typeof(SceneEditBoxSelectTool));
                if (component == null)
                {
                    component = driver.AddComponent(typeof(SceneEditBoxSelectTool));
                }
                if (component == null)
                {
                    if (createdDriver)
                    {
                        UnityEngine.Object.Destroy(driver);
                    }
                }
                else
                {
                    if (createdDriver)
                    {
                        UnityEngine.Object.DontDestroyOnLoad(driver);
                    }
                }
            }
            catch (Exception)
            {
                // Rendering setup must not break the queried player state.
                stealthState = false;
            }
            return stealthState;
        }

        public static void Draw(SceneEditBoxSelectTool self)
        {
            if (self == null)
            {
                return;
            }
            Event currentEvent = Event.current;
            if (currentEvent == null)
            {
                return;
            }

            GameObject driverObject = self.gameObject;
            if (driverObject == null || driverObject.name != "__esp_driver")
            {
                return;
            }

            int screenWidth = Screen.width;
            int screenHeight = Screen.height;
            float panelWidth = Mathf.Clamp((float)screenWidth * 0.42f, 360f, 500f);
            float panelHeight = 430f;
            int state = (int)self.{{SCENE_STATE_FIELD}}.x;
            bool menuOpen = self.{{SCENE_MENU_FIELD}};

            if ((state & StateInitialized) == 0)
            {
                state = StateInitialized | EspMask | DefaultAimState;
                self.{{SCENE_POSITION_FIELD}} = new Vector2(
                    ((float)screenWidth - panelWidth) * 0.5f,
                    ((float)screenHeight - panelHeight) * 0.5f);
                self.{{SCENE_STATE_FIELD}} = new Vector2((float)state, 0f);
                menuOpen = false;
            }

            int mask = state & EspMask;
            int activeTab = (state & TabMask) >> TabShift;
            if (activeTab > 2)
            {
                activeTab = 0;
            }
            int tapCount = (state & TapMask) >> TapShift;
            int aimMode = (state & AimModeMask) >> AimModeShift;
            int headRateIndex = (state & HeadRateMask) >> HeadRateShift;
            float encodedAuxState = self.{{SCENE_STATE_FIELD}}.y;
            int auxState;
            int lastTapTick;
            if (encodedAuxState <= -AuxStateMarker)
            {
                int packedAuxState = (int)(-encodedAuxState - AuxStateMarker);
                auxState = packedAuxState & AuxMask;
                lastTapTick = packedAuxState >> AuxTickShift;
            }
            else
            {
                auxState = 0;
                lastTapTick = (int)(Mathf.Abs(encodedAuxState) * 4f);
            }
            if ((state & AimEnabled) != 0 && (state & AimSystemEnabled) != 0)
            {
                state &= ~AimSystemEnabled;
            }
            bool threeFingerActive = (state & StateThreeFinger) != 0;
            bool threeFingersDown = Input.touchCount >= 3;

            if (threeFingersDown && !threeFingerActive)
            {
                state |= StateThreeFinger;
            }
            else if (!threeFingersDown && threeFingerActive)
            {
                state &= ~StateThreeFinger;
                int nowTick = (int)(Time.unscaledTime * 4f);
                if (lastTapTick > 0 && nowTick - lastTapTick > 12)
                {
                    tapCount = 0;
                }
                tapCount++;
                if (tapCount >= 5)
                {
                    tapCount = 0;
                    menuOpen = true;
                }
                state = (state & ~TapMask) | (tapCount << TapShift);
                lastTapTick = nowTick;
            }

            float maxPanelX = (float)screenWidth - panelWidth - 8f;
            float maxPanelY = (float)screenHeight - panelHeight - 8f;
            if (maxPanelX < 8f) maxPanelX = 8f;
            if (maxPanelY < 8f) maxPanelY = 8f;
            float panelX = Mathf.Clamp(self.{{SCENE_POSITION_FIELD}}.x, 8f, maxPanelX);
            float panelY = Mathf.Clamp(self.{{SCENE_POSITION_FIELD}}.y, 8f, maxPanelY);
            float rowHeight = 43f;
            float firstRowY = panelY + 58f;
            float footerY = panelY + panelHeight - 55f;
            Rect panelRect = new Rect(panelX, panelY, panelWidth, panelHeight);
            Rect headerRect = new Rect(panelX, panelY, panelWidth, 49f);
            Rect closeRect = new Rect(panelX + panelWidth - 43f, panelY + 9f, 32f, 30f);
            Rect row1Rect = new Rect(panelX + 18f, firstRowY, panelWidth - 36f, 40f);
            Rect row2Rect = new Rect(panelX + 18f, firstRowY + rowHeight, panelWidth - 36f, 40f);
            Rect row3Rect = new Rect(panelX + 18f, firstRowY + rowHeight * 2f, panelWidth - 36f, 40f);
            Rect row4Rect = new Rect(panelX + 18f, firstRowY + rowHeight * 3f, panelWidth - 36f, 40f);
            Rect row5Rect = new Rect(panelX + 18f, firstRowY + rowHeight * 4f, panelWidth - 36f, 40f);
            Rect row6Rect = new Rect(panelX + 18f, firstRowY + rowHeight * 5f, panelWidth - 36f, 40f);
            Rect row7Rect = new Rect(panelX + 18f, firstRowY + rowHeight * 6f, panelWidth - 36f, 40f);
            float tabWidth = (panelWidth - 32f) / 3f;
            Rect espTab = new Rect(panelX + 12f, footerY, tabWidth, 42f);
            Rect aimTab = new Rect(panelX + 16f + tabWidth, footerY, tabWidth, 42f);
            Rect settingsTab = new Rect(panelX + 20f + tabWidth * 2f, footerY, tabWidth, 42f);

            int rowCount = 0;
            if (menuOpen)
            {
                if (activeTab == 0)
                {
                    rowCount = 6;
                }
                else if (activeTab == 1)
                {
                    rowCount = 2;
                    if ((state & AimEnabled) != 0)
                    {
                        rowCount = 6;
                    }
                    else if ((state & AimSystemEnabled) != 0)
                    {
                        rowCount = 4;
                    }
                    else
                    {
                        rowCount = 3;
                    }
                }
                else
                {
                    rowCount = 4;
                }
            }

            bool dragging = (state & StateDragging) != 0;
            bool releasedDrag = false;
            Vector2 pointer = currentEvent.mousePosition;
            if (menuOpen && currentEvent.type == EventType.MouseDown
                && headerRect.Contains(pointer) && !closeRect.Contains(pointer))
            {
                state |= StateDragging;
                dragging = true;
                currentEvent.Use();
            }
            else if (menuOpen && currentEvent.type == EventType.MouseDrag && dragging)
            {
                Vector2 delta = currentEvent.delta;
                panelX = Mathf.Clamp(panelX + delta.x, 8f, maxPanelX);
                panelY = Mathf.Clamp(panelY + delta.y, 8f, maxPanelY);
                self.{{SCENE_POSITION_FIELD}} = new Vector2(panelX, panelY);
                currentEvent.Use();
            }
            else if (currentEvent.type == EventType.MouseUp && dragging)
            {
                state &= ~StateDragging;
                dragging = false;
                releasedDrag = true;
                currentEvent.Use();
            }

            if (menuOpen && currentEvent.type == EventType.MouseUp
                && !dragging && !releasedDrag)
            {
                if (closeRect.Contains(pointer))
                {
                    menuOpen = false;
                }
                else if (espTab.Contains(pointer))
                {
                    activeTab = 0;
                }
                else if (aimTab.Contains(pointer))
                {
                    activeTab = 1;
                }
                else if (settingsTab.Contains(pointer))
                {
                    activeTab = 2;
                }
                else
                {
                    int selectedRow = -1;
                    if (row1Rect.Contains(pointer)) selectedRow = 0;
                    else if (row2Rect.Contains(pointer)) selectedRow = 1;
                    else if (row3Rect.Contains(pointer)) selectedRow = 2;
                    else if (row4Rect.Contains(pointer)) selectedRow = 3;
                    else if (row5Rect.Contains(pointer)) selectedRow = 4;
                    else if (row6Rect.Contains(pointer)) selectedRow = 5;
                    else if (row7Rect.Contains(pointer)) selectedRow = 6;

                    if (selectedRow >= 0 && selectedRow < rowCount)
                    {
                        if (activeTab == 0)
                        {
                            int espBit = selectedRow == 0 ? EspMaster
                                : (selectedRow == 1 ? EspBox
                                : (selectedRow == 2 ? EspTracer
                                : (selectedRow == 3 ? EspHealth
                                : (selectedRow == 4 ? EspName : EspDistance))));
                            mask ^= espBit;
                        }
                        else if (activeTab == 1)
                        {
                            int action = 0;
                            if (selectedRow == 0) action = AimActionSilentToggle;
                            else if (selectedRow == 1) action = AimActionSystemToggle;
                            else if ((state & AimEnabled) != 0)
                            {
                                if (selectedRow == 2) action = AimActionSilentTarget;
                                else if (selectedRow == 3) action = AimActionHeadRate;
                                else if (selectedRow == 4) action = AimActionFov;
                                else if (selectedRow == 5) action = AimActionNoRecoil;
                            }
                            else if ((state & AimSystemEnabled) != 0)
                            {
                                if (selectedRow == 2) action = AimActionSystemTarget;
                                else if (selectedRow == 3) action = AimActionNoRecoil;
                            }
                            else if (selectedRow == 2)
                            {
                                action = AimActionNoRecoil;
                            }
                            if (action == AimActionSilentToggle)
                            {
                                state ^= AimEnabled;
                                if ((state & AimEnabled) != 0)
                                {
                                    state &= ~AimSystemEnabled;
                                }
                            }
                            else if (action == AimActionSystemToggle)
                            {
                                state ^= AimSystemEnabled;
                                if ((state & AimSystemEnabled) != 0)
                                {
                                    state &= ~AimEnabled;
                                }
                            }
                            else if (action == AimActionSilentTarget)
                            {
                                aimMode = (aimMode + 1) % 3;
                                state = (state & ~AimModeMask)
                                    | (aimMode << AimModeShift);
                            }
                            else if (action == AimActionHeadRate)
                            {
                                headRateIndex = (headRateIndex + 1) % 5;
                                state = (state & ~HeadRateMask)
                                    | (headRateIndex << HeadRateShift);
                            }
                            else if (action == AimActionFov)
                            {
                                mask ^= EspFov;
                            }
                            else if (action == AimActionSystemTarget)
                            {
                                state ^= AimSystemHead;
                            }
                            else if (action == AimActionNoRecoil)
                            {
                                state ^= NoRecoil;
                            }
                        }
                        else if (selectedRow == 0)
                        {
                            auxState ^= AuxFastParachute;
                        }
                        else if (selectedRow == 1)
                        {
                            auxState ^= AuxSpeedRunning;
                        }
                        else if (selectedRow == 2)
                        {
                            mask = EspMask;
                            state &= ~(AimEnabled | AimModeMask | NoRecoil
                                | HeadRateMask | AimSystemEnabled | AimSystemHead);
                            state |= DefaultAimState;
                            aimMode = 2;
                            headRateIndex = 3;
                            auxState &= AuxSpeedRunningApplied;
                        }
                        else if (selectedRow == 3)
                        {
                            menuOpen = false;
                        }
                    }
                }
                if (panelRect.Contains(pointer))
                {
                    currentEvent.Use();
                }
            }

            state = (state & ~EspMask) | mask;
            state = (state & ~TabMask) | (activeTab << TabShift);
            self.{{SCENE_MENU_FIELD}} = menuOpen;
            self.{{SCENE_POSITION_FIELD}} = new Vector2(panelX, panelY);
            int packedAux = (lastTapTick << AuxTickShift) | (auxState & AuxMask);
            self.{{SCENE_STATE_FIELD}} = new Vector2(
                (float)state,
                -AuxStateMarker - (float)packedAux);

            if (currentEvent.type != EventType.Repaint)
            {
                return;
            }

            Matrix4x4 savedMatrix = GUI.matrix;
            Color savedColor = GUI.color;
            try
            {
                GUI.matrix = Matrix4x4.identity;
                Texture2D pixel = Texture2D.whiteTexture;
                if (pixel != null
                    && screenWidth > 0 && screenHeight > 0)
                {
                    Camera camera = Camera.main;
                    Player localPlayer = GameFacade.CurrentLocalPlayer();
                    Transform localRoot = localPlayer == null ? null : localPlayer.RootTransform;

                    if ((state & AimEnabled) != 0 && (mask & EspFov) != 0)
                    {
                        GUI.color = new Color(1f, 1f, 1f, 0.85f);
                        float circleX = (float)screenWidth * 0.5f;
                        float circleY = (float)screenHeight * 0.5f;
                        for (int segment = 0; segment < 64; segment++)
                        {
                            float angle0 = (float)segment * 0.09817477f;
                            float angle1 = (float)(segment + 1) * 0.09817477f;
                            float x0 = circleX + Mathf.Cos(angle0) * 100f;
                            float y0 = circleY + Mathf.Sin(angle0) * 100f;
                            float x1 = circleX + Mathf.Cos(angle1) * 100f;
                            float y1 = circleY + Mathf.Sin(angle1) * 100f;
                            float dx = x1 - x0;
                            float dy = y1 - y0;
                            float length = Mathf.Sqrt(dx * dx + dy * dy);
                            float angle = Mathf.Atan2(dy, dx) * 57.29578f;
                            GUI.matrix = Matrix4x4.TRS(
                                new Vector3(x0, y0, 0f),
                                Quaternion.Euler(0f, 0f, angle),
                                Vector3.one);
                            GUI.DrawTexture(new Rect(0f, -0.75f, length, 1.5f), pixel);
                        }
                        GUI.matrix = Matrix4x4.identity;
                    }

                    if ((mask & EspMaster) != 0)
                    {
                        {{MATCH_TYPE}} match = GameFacade.CurrentMatch();
                        IList players = match == null ? null : match.{{MATCH_PLAYERS_METHOD}}();
                        GameObject localObject = localPlayer == null
                            ? null : localPlayer.gameObject;
                        if (camera != null && localPlayer != null
                            && localObject != null && localObject.activeInHierarchy
                            && localRoot != null && players != null)
                        {
                            for (int index = 0; index < players.Count; index++)
                            {
                                try
                                {
                                Player player = players[index] as Player;
                                if (player == null)
                                {
                                    continue;
                                }
                                GameObject playerObject = player.gameObject;
                                if (playerObject == null || !playerObject.activeInHierarchy)
                                {
                                    continue;
                                }
                                Transform root = player.RootTransform;
                                if (player.IsLocalPlayer()
                                    || player.IsLocalTeammate(false) || !player.IsVisible())
                                {
                                    continue;
                                }

                                bool dying = player.IsDieing;
                                int health = player.CurHP;
                                int maximumHealth = player.MaxHP;
                                if (health <= 0 && !dying)
                                {
                                    continue;
                                }
                                Transform head = player.GetHeadTF();
                                if (root == null || head == null)
                                {
                                    continue;
                                }

                                float distance = Vector3.Distance(localRoot.position, root.position);
                                if (distance > 250f)
                                {
                                    continue;
                                }
                                Vector3 feetScreen = camera.WorldToScreenPoint(root.position);
                                Vector3 headScreen = camera.WorldToScreenPoint(head.position);
                                if (feetScreen.z <= 0f || headScreen.z <= 0f)
                                {
                                    continue;
                                }
                                if (float.IsNaN(feetScreen.x) || float.IsNaN(feetScreen.y)
                                    || float.IsNaN(feetScreen.z) || float.IsNaN(headScreen.x)
                                    || float.IsNaN(headScreen.y) || float.IsNaN(headScreen.z)
                                    || float.IsInfinity(feetScreen.x) || float.IsInfinity(feetScreen.y)
                                    || float.IsInfinity(headScreen.x) || float.IsInfinity(headScreen.y))
                                {
                                    continue;
                                }

                                float height = Mathf.Abs(headScreen.y - feetScreen.y) * 1.0909091f;
                                if (height < 2f)
                                {
                                    continue;
                                }
                                float width = height * 0.5f;
                                float left = headScreen.x - width * 0.5f;
                                float top = (float)screenHeight - headScreen.y;
                                float thickness = 1.5f;
                                if (float.IsNaN(left) || float.IsNaN(top)
                                    || float.IsInfinity(left) || float.IsInfinity(top)
                                    || left > (float)screenWidth || left + width < 0f
                                    || top > (float)screenHeight || top + height < 0f)
                                {
                                    continue;
                                }
                                if ((mask & EspBox) != 0)
                                {
                                    GUI.color = Color.white;
                                    GUI.DrawTexture(new Rect(left, top, width, thickness), pixel);
                                    GUI.DrawTexture(new Rect(
                                        left, top + height - thickness, width, thickness), pixel);
                                    GUI.DrawTexture(new Rect(left, top, thickness, height), pixel);
                                    GUI.DrawTexture(new Rect(
                                        left + width - thickness, top, thickness, height), pixel);
                                }

                                if ((mask & EspTracer) != 0)
                                {
                                    float startX = (float)screenWidth * 0.5f;
                                    float startY = 80f;
                                    float endX = left + width * 0.5f;
                                    float endY = top + height / 35f;
                                    float tracerX = endX - startX;
                                    float tracerY = endY - startY;
                                    float tracerLength = Mathf.Sqrt(
                                        tracerX * tracerX + tracerY * tracerY);
                                    float tracerAngle = Mathf.Atan2(
                                        tracerY, tracerX) * 57.29578f;
                                    GUI.color = Color.white;
                                    GUI.matrix = Matrix4x4.TRS(
                                        new Vector3(startX, startY, 0f),
                                        Quaternion.Euler(0f, 0f, tracerAngle),
                                        Vector3.one);
                                    GUI.DrawTexture(new Rect(
                                        0f, -thickness * 0.5f,
                                        tracerLength, thickness), pixel);
                                    GUI.matrix = Matrix4x4.identity;
                                }

                                if ((mask & EspHealth) != 0)
                                {
                                    float healthRatio = maximumHealth > 0
                                        ? Mathf.Clamp01((float)health / (float)maximumHealth)
                                        : 0f;
                                    float healthX = left + width + 2f;
                                    GUI.color = new Color(0f, 0f, 0f, 0.9f);
                                    GUI.DrawTexture(new Rect(healthX, top, 5f, height), pixel);
                                    GUI.color = dying || healthRatio < 0.3f
                                        ? new Color(1f, 0f, 0f, 1f)
                                        : (healthRatio <= 0.6f
                                            ? new Color(1f, 1f, 0f, 1f)
                                            : new Color(0f, 1f, 0f, 1f));
                                    GUI.DrawTexture(new Rect(
                                        healthX + 1f,
                                        top + height - height * healthRatio,
                                        3f,
                                        height * healthRatio), pixel);
                                }

                                float labelScale = 0.72f;
                                if ((mask & EspName) != 0)
                                {
                                    string nickname = player.NickName;
                                    if (nickname == null) nickname = "?";
                                    GUI.color = dying
                                        ? new Color(1f, 0f, 0f, 1f)
                                        : new Color(1f, 1f, 0f, 1f);
                                    float nicknameWidth = Mathf.Clamp(
                                        (float)nickname.Length * 6.2f, width, 220f);
                                    GUI.matrix = Matrix4x4.TRS(
                                        new Vector3(
                                            left + width * 0.5f - nicknameWidth * 0.5f,
                                            top - 14f,
                                            0f),
                                        Quaternion.identity,
                                        new Vector3(labelScale, labelScale, 1f));
                                    GUI.Label(new Rect(
                                        0f, 0f,
                                        nicknameWidth / labelScale,
                                        18f / labelScale), nickname);
                                    GUI.matrix = Matrix4x4.identity;
                                }

                                if ((mask & EspDistance) != 0)
                                {
                                    int distanceValue = (int)distance;
                                    if (distanceValue < 0) distanceValue = 0;
                                    if (distanceValue > 999) distanceValue = 999;
                                    int digitCount = distanceValue >= 100 ? 3
                                        : (distanceValue >= 10 ? 2 : 1);
                                    float glyphWidth = 6f;
                                    float glyphHeight = 10f;
                                    float glyphThickness = 1.5f;
                                    float glyphAdvance = 8f;
                                    float meterWidth = 7f;
                                    float distanceWidth = digitCount * glyphAdvance
                                        + meterWidth + 2f;
                                    float distanceX = left + width * 0.5f
                                        - distanceWidth * 0.5f;
                                    float distanceY = top + height + 5f;
                                    GUI.color = Color.white;
                                    int divisor = digitCount == 3 ? 100
                                        : (digitCount == 2 ? 10 : 1);
                                    for (int digitIndex = 0; digitIndex < digitCount; digitIndex++)
                                    {
                                        int digit = (distanceValue / divisor) % 10;
                                        int segments = digit == 0 ? 63
                                            : (digit == 1 ? 6
                                            : (digit == 2 ? 91
                                            : (digit == 3 ? 79
                                            : (digit == 4 ? 102
                                            : (digit == 5 ? 109
                                            : (digit == 6 ? 125
                                            : (digit == 7 ? 7
                                            : (digit == 8 ? 127 : 111))))))));
                                        float glyphX = distanceX + digitIndex * glyphAdvance;
                                        float middleY = distanceY + glyphHeight * 0.5f
                                            - glyphThickness * 0.5f;
                                        if ((segments & 1) != 0)
                                            GUI.DrawTexture(new Rect(
                                                glyphX, distanceY, glyphWidth, glyphThickness), pixel);
                                        if ((segments & 2) != 0)
                                            GUI.DrawTexture(new Rect(
                                                glyphX + glyphWidth - glyphThickness,
                                                distanceY, glyphThickness, glyphHeight * 0.5f), pixel);
                                        if ((segments & 4) != 0)
                                            GUI.DrawTexture(new Rect(
                                                glyphX + glyphWidth - glyphThickness,
                                                middleY, glyphThickness, glyphHeight * 0.5f), pixel);
                                        if ((segments & 8) != 0)
                                            GUI.DrawTexture(new Rect(
                                                glyphX, distanceY + glyphHeight - glyphThickness,
                                                glyphWidth, glyphThickness), pixel);
                                        if ((segments & 16) != 0)
                                            GUI.DrawTexture(new Rect(
                                                glyphX, middleY, glyphThickness, glyphHeight * 0.5f), pixel);
                                        if ((segments & 32) != 0)
                                            GUI.DrawTexture(new Rect(
                                                glyphX, distanceY, glyphThickness, glyphHeight * 0.5f), pixel);
                                        if ((segments & 64) != 0)
                                            GUI.DrawTexture(new Rect(
                                                glyphX, middleY, glyphWidth, glyphThickness), pixel);
                                        divisor /= 10;
                                    }
                                    float meterX = distanceX + digitCount * glyphAdvance + 1f;
                                    float meterY = distanceY + 2f;
                                    GUI.DrawTexture(new Rect(
                                        meterX, meterY, glyphThickness, glyphHeight - 2f), pixel);
                                    GUI.DrawTexture(new Rect(
                                        meterX + 3f, meterY, glyphThickness, glyphHeight - 2f), pixel);
                                    GUI.DrawTexture(new Rect(
                                        meterX + glyphThickness, meterY,
                                        2f, glyphThickness), pixel);
                                    GUI.DrawTexture(new Rect(
                                        meterX + glyphThickness, meterY + 4f,
                                        2f, glyphThickness), pixel);
                                    GUI.matrix = Matrix4x4.identity;
                                }
                                }
                                catch (Exception)
                                {
                                    // A recycled entity is skipped without aborting the frame.
                                }
                            }
                        }
                    }

                    if (menuOpen)
                    {
                        GUI.matrix = Matrix4x4.identity;
                        GUI.color = new Color(0.018f, 0.02f, 0.025f, 0.98f);
                        GUI.DrawTexture(panelRect, pixel);
                        GUI.color = new Color(0.09f, 0.1f, 0.12f, 1f);
                        GUI.DrawTexture(headerRect, pixel);
                        GUI.color = new Color(0.75f, 0.78f, 0.84f, 1f);
                        float titleWidth = 96f;
                        GUI.Label(new Rect(
                            panelX + panelWidth * 0.5f - titleWidth * 0.5f,
                            panelY + 14f, titleWidth, 24f), "ESP CONTROL");

                        GUI.color = new Color(0.5f, 0.12f, 0.14f, 1f);
                        GUI.DrawTexture(closeRect, pixel);
                        GUI.color = Color.white;
                        GUI.Label(new Rect(
                            closeRect.x + 11f, closeRect.y + 5f, 18f, 20f), "X");

                        for (int row = 0; row < rowCount; row++)
                        {
                            Rect rowRect = row == 0 ? row1Rect
                                : (row == 1 ? row2Rect
                                : (row == 2 ? row3Rect
                                : (row == 3 ? row4Rect
                                : (row == 4 ? row5Rect
                                : (row == 5 ? row6Rect : row7Rect)))));
                            int rowBit = 0;
                            string rowLabel = null;
                            if (activeTab == 0)
                            {
                                rowBit = row == 0 ? EspMaster
                                    : (row == 1 ? EspBox
                                    : (row == 2 ? EspTracer
                                    : (row == 3 ? EspHealth
                                    : (row == 4 ? EspName : EspDistance))));
                                rowLabel = row == 0 ? "Enable ESP"
                                    : (row == 1 ? "Player box"
                                    : (row == 2 ? "Top tracer"
                                    : (row == 3 ? "Health bar"
                                    : (row == 4 ? "Player name" : "Distance"))));
                            }
                            else if (activeTab == 1)
                            {
                                if (row == 0)
                                {
                                    rowBit = AimEnabled;
                                    rowLabel = "Silent aim";
                                }
                                else if (row == 1)
                                {
                                    rowBit = AimSystemEnabled;
                                    rowLabel = "Aim system";
                                }
                                else if ((state & AimEnabled) != 0)
                                {
                                    if (row == 2)
                                    {
                                        rowLabel = aimMode == 0 ? "Target: BODY"
                                            : (aimMode == 1 ? "Target: HEAD" : "Target: MIXED");
                                    }
                                    else if (row == 3)
                                    {
                                        rowLabel = headRateIndex == 0 ? "Headshot rate: 0%"
                                            : (headRateIndex == 1 ? "Headshot rate: 25%"
                                            : (headRateIndex == 2 ? "Headshot rate: 50%"
                                            : (headRateIndex == 3 ? "Headshot rate: 75%"
                                            : "Headshot rate: 100%")));
                                    }
                                    else if (row == 4)
                                    {
                                        rowBit = EspFov;
                                        rowLabel = "Aim FOV circle";
                                    }
                                    else if (row == 5)
                                    {
                                        rowBit = NoRecoil;
                                        rowLabel = "No recoil";
                                    }
                                }
                                else if ((state & AimSystemEnabled) != 0)
                                {
                                    if (row == 2)
                                    {
                                        rowLabel = (state & AimSystemHead) != 0
                                            ? "Aim system target: HEAD"
                                            : "Aim system target: NECK";
                                    }
                                    else if (row == 3)
                                    {
                                        rowBit = NoRecoil;
                                        rowLabel = "No recoil";
                                    }
                                }
                                else if (row == 2)
                                {
                                    rowBit = NoRecoil;
                                    rowLabel = "No recoil";
                                }
                            }
                            else
                            {
                                if (row == 0)
                                {
                                    rowBit = -AuxFastParachute;
                                    rowLabel = "Fast parachute";
                                }
                                else if (row == 1)
                                {
                                    rowBit = -AuxSpeedRunning;
                                    rowLabel = "Speed running x3";
                                }
                                else
                                {
                                    rowLabel = row == 2 ? "RESET DEFAULTS" : "HIDE MENU";
                                }
                            }
                            bool showToggle = rowBit != 0;
                            GUI.color = new Color(0.045f, 0.048f, 0.058f, 1f);
                            GUI.DrawTexture(rowRect, pixel);
                            GUI.color = new Color(0.82f, 0.84f, 0.88f, 1f);
                            GUI.Label(new Rect(
                                rowRect.x + 14f, rowRect.y + 10f,
                                rowRect.width - (showToggle ? 90f : 28f), 22f),
                                rowLabel);

                            if (showToggle)
                            {
                                bool enabled = rowBit < 0
                                    ? (auxState & -rowBit) != 0
                                    : (rowBit <= EspFov
                                        ? (mask & rowBit) != 0
                                        : (state & rowBit) != 0);
                                Rect track = new Rect(
                                    rowRect.x + rowRect.width - 66f,
                                    rowRect.y + 7f, 54f, 26f);
                                GUI.color = enabled
                                    ? new Color(0.92f, 0.94f, 0.97f, 1f)
                                    : new Color(0.16f, 0.17f, 0.2f, 1f);
                                GUI.DrawTexture(track, pixel);
                                GUI.color = enabled
                                    ? new Color(0.055f, 0.06f, 0.075f, 1f)
                                    : new Color(0.92f, 0.94f, 0.97f, 1f);
                                float knobX = enabled ? track.x + 31f : track.x + 3f;
                                GUI.DrawTexture(new Rect(
                                    knobX, track.y + 3f, 20f, 20f), pixel);
                            }
                        }

                        GUI.color = activeTab == 0
                            ? new Color(0.93f, 0.94f, 0.97f, 1f)
                            : new Color(0.035f, 0.038f, 0.046f, 1f);
                        GUI.DrawTexture(espTab, pixel);
                        GUI.color = activeTab == 0
                            ? new Color(0.04f, 0.045f, 0.055f, 1f)
                            : new Color(0.65f, 0.67f, 0.72f, 1f);
                        GUI.Label(new Rect(
                            espTab.x + espTab.width * 0.5f - 12f,
                            espTab.y + 11f, 36f, 22f), "ESP");

                        GUI.color = activeTab == 1
                            ? new Color(0.93f, 0.94f, 0.97f, 1f)
                            : new Color(0.035f, 0.038f, 0.046f, 1f);
                        GUI.DrawTexture(aimTab, pixel);
                        GUI.color = activeTab == 1
                            ? new Color(0.04f, 0.045f, 0.055f, 1f)
                            : new Color(0.65f, 0.67f, 0.72f, 1f);
                        GUI.Label(new Rect(
                            aimTab.x + aimTab.width * 0.5f - 12f,
                            aimTab.y + 11f, 36f, 22f), "AIM");

                        GUI.color = activeTab == 2
                            ? new Color(0.93f, 0.94f, 0.97f, 1f)
                            : new Color(0.035f, 0.038f, 0.046f, 1f);
                        GUI.DrawTexture(settingsTab, pixel);
                        GUI.color = activeTab == 2
                            ? new Color(0.04f, 0.045f, 0.055f, 1f)
                            : new Color(0.65f, 0.67f, 0.72f, 1f);
                        GUI.Label(new Rect(
                            settingsTab.x + settingsTab.width * 0.5f - 31f,
                            settingsTab.y + 11f, 80f, 22f), "SETTINGS");
                    }
                }
            }
            catch (Exception)
            {
                // A transient Unity object is skipped for this event.
            }

            GUI.matrix = savedMatrix;
            GUI.color = savedColor;
        }

        public static {{AIM_INFO_TYPE}} SilentAim(Player self)
        {
            if (self == null)
            {
                return null;
            }
            {{AIM_INFO_TYPE}} info = self.{{PLAYER_AIM_INFO_FIELD}};
            if (info == null)
            {
                return info;
            }
            try
            {
                GameObject driver = GameObject.Find("__esp_driver");
            SceneEditBoxSelectTool menu = driver == null
                ? null
                : (SceneEditBoxSelectTool)driver.GetComponent(typeof(SceneEditBoxSelectTool));
            int state = menu == null ? 0 : (int)menu.{{SCENE_STATE_FIELD}}.x;
            if ((state & AimEnabled) == 0 || (state & AimSystemEnabled) != 0)
            {
                return info;
            }

            {{MATCH_TYPE}} match = GameFacade.CurrentMatch();
            IList players = match == null ? null : match.{{MATCH_PLAYERS_METHOD}}();
            Camera camera = Camera.main;
            if (players == null || camera == null)
            {
                return info;
            }

            int aimMode = (state & AimModeMask) >> AimModeShift;
            int headRate = ((state & HeadRateMask) >> HeadRateShift) * 25;
            bool aimAtHead = aimMode == 1
                || (aimMode == 2 && UnityEngine.Random.Range(0, 100) < headRate);
            Vector3 aimStart = self.AimStartPostion;
            float bestScore = 10000f;
            Collider bestCollider = null;
            Vector3 bestPosition = Vector3.zero;

            for (int index = 0; index < players.Count; index++)
            {
                Player candidate = players[index] as Player;
                GameObject candidateObject = candidate == null ? null : candidate.gameObject;
                if (candidateObject == null || !candidateObject.activeInHierarchy
                    || candidate.IsLocalPlayer()
                    || candidate.CurHP <= 0
                    || candidate.IsLocalTeammate(false)
                    || candidate.IsLocalTeammate(true))
                {
                    continue;
                }

                Transform root = candidate.RootTransform;
                Transform head = candidate.GetHeadTF();
                Collider headCollider = candidate.HeadCollider;
                if (root == null)
                {
                    continue;
                }

                Vector3 hitPosition;
                Collider hitCollider;
                if (aimAtHead)
                {
                    if (head == null || headCollider == null)
                    {
                        continue;
                    }
                    hitPosition = head.position;
                    hitCollider = headCollider;
                }
                else
                {
                    hitPosition = root.position + new Vector3(0f, 0.9f, 0f);
                    hitCollider = (Collider)root.GetComponent("CapsuleCollider");
                    if (hitCollider == null)
                    {
                        if (head == null || headCollider == null)
                        {
                            continue;
                        }
                        hitCollider = headCollider;
                    }
                }

                if (Vector3.Distance(hitPosition, aimStart) > 150f)
                {
                    continue;
                }
                Vector3 screen = camera.WorldToScreenPoint(hitPosition);
                if (screen.z <= 1f
                    || float.IsNaN(screen.x) || float.IsNaN(screen.y)
                    || float.IsNaN(screen.z) || float.IsInfinity(screen.x)
                    || float.IsInfinity(screen.y) || float.IsInfinity(screen.z))
                {
                    continue;
                }
                float dx = screen.x - (float)Screen.width * 0.5f;
                float dy = screen.y - (float)Screen.height * 0.5f;
                float score = dx * dx + dy * dy;
                if (float.IsNaN(score) || float.IsInfinity(score)
                    || score > 10000f || score >= bestScore)
                {
                    continue;
                }

                bestScore = score;
                bestCollider = hitCollider;
                bestPosition = hitPosition;
            }

            if (bestCollider != null)
            {
                Vector3 rayDirection = Vector3.Normalize(bestPosition - aimStart);
                info.{{AIM_GAME_OBJECT_FIELD}} = bestCollider.gameObject;
                info.{{AIM_COLLIDER_FIELD}} = bestCollider;
                info.{{AIM_HIT_POSITION_FIELD}} = bestPosition;
                info.{{AIM_TRACE_POSITION_FIELD}} = bestPosition;
                info.{{AIM_DIRECTION_FIELD}} = rayDirection;
                info.{{AIM_ORIGIN_FIELD}} = aimStart;
                info.{{AIM_SECONDARY_ORIGIN_FIELD}} = aimStart;
                info.{{AIM_HIT_TYPE_FIELD}} = ({{AIM_HIT_TYPE}})1;
                info.{{AIM_FLAG_A_FIELD}} = false;
                info.{{AIM_FLAG_B_FIELD}} = false;
                info.{{AIM_SHORT_FIELD}} = (short)0;
            }
                return info;
            }
            catch (Exception)
            {
                return info;
            }
        }

        public static bool AimSystem(Player self)
        {
            if (self == null)
            {
                return false;
            }
            bool original = false;
            try
            {
                original = self.EspBaseIsMovableEntity();
                GameObject driver = GameObject.Find("__esp_driver");
            SceneEditBoxSelectTool menu = driver == null
                ? null
                : (SceneEditBoxSelectTool)driver.GetComponent(typeof(SceneEditBoxSelectTool));
            int state = menu == null ? 0 : (int)menu.{{SCENE_STATE_FIELD}}.x;
            if ((state & AimSystemEnabled) == 0 || (state & AimEnabled) != 0
                || self.gameObject == null || !self.gameObject.activeInHierarchy
                || self.IsLocalPlayer() || self.CurHP <= 0
                || self.IsLocalTeammate(false) || self.IsLocalTeammate(true))
            {
                return original;
            }

            Collider targetCollider = null;
            if ((state & AimSystemHead) != 0)
            {
                targetCollider = self.HeadCollider;
            }
            else
            {
                Transform neck = self.NeckBone;
                IList fireColliders = self.FireColliders;
                float nearestDistance = 10000f;
                if (neck != null && fireColliders != null)
                {
                    for (int index = 0; index < fireColliders.Count; index++)
                    {
                        Collider candidateCollider = fireColliders[index] as Collider;
                        if (candidateCollider == null)
                        {
                            continue;
                        }

                        float distance = Vector3.Distance(
                            candidateCollider.transform.position, neck.position);
                        if (distance < nearestDistance)
                        {
                            nearestDistance = distance;
                            targetCollider = candidateCollider;
                        }
                    }
                }

                if (targetCollider == null && neck != null)
                {
                    targetCollider = (Collider)neck.GetComponent(typeof(Collider));
                }
                if (targetCollider == null)
                {
                    Transform root = self.RootTransform;
                    targetCollider = root == null
                        ? null
                        : (Collider)root.GetComponent("CapsuleCollider");
                }
                if (targetCollider == null)
                {
                    targetCollider = self.HeadCollider;
                }
            }

            if (targetCollider == null)
            {
                return original;
            }
            self.EspLockedAimingCollider = targetCollider;
                return true;
            }
            catch (Exception)
            {
                return original;
            }
        }

        public static void FastMovementUpdate(
            PlayerNetwork self, float gameTime, float deltaTime)
        {
            try
            {
                if (self.IsLocalPlayer() && self.gameObject != null
                    && self.gameObject.activeInHierarchy)
                {
                    GameObject driver = GameObject.Find("__esp_driver");
                    SceneEditBoxSelectTool menu = driver == null
                        ? null
                        : (SceneEditBoxSelectTool)driver.GetComponent(
                            typeof(SceneEditBoxSelectTool));
                    float encodedAuxState = menu == null ? 0f : menu.{{SCENE_STATE_FIELD}}.y;
                    if (encodedAuxState <= -AuxStateMarker)
                    {
                        int packedAuxState =
                            (int)(-encodedAuxState - AuxStateMarker);
                        int auxState = packedAuxState & AuxMask;
                        int lastTapTick = packedAuxState >> AuxTickShift;
                        PlayerAttributes attributes = self.Attributes;
                        if (attributes != null)
                        {
                            bool speedRunning =
                                (auxState & AuxSpeedRunning) != 0;
                            bool speedRunningApplied =
                                (auxState & AuxSpeedRunningApplied) != 0;
                            if (speedRunning)
                            {
                                attributes.SetSpecialRunSpeedScaleByKeyAndValue(
                                    PlayerAttributes.{{SPEED_TYPE}}.BuffSystem,
                                    SpeedRunningKey, 3f);
                                auxState |= AuxSpeedRunningApplied;
                            }
                            else if (speedRunningApplied)
                            {
                                attributes.RemoveSpecialRunSpeedScaleByKey(
                                    PlayerAttributes.{{SPEED_TYPE}}.BuffSystem,
                                    SpeedRunningKey);
                                auxState &= ~AuxSpeedRunningApplied;
                            }
                        }

                        if ((auxState & AuxFastParachute) != 0)
                        {
                            bool skySurfing = self.IsSkySurfing;
                            bool skyDiving = self.IsSkyDiving;
                            bool parachuting = self.IsParachuting;
                            if (skySurfing)
                            {
                                self.RequestSkyDiving();
                            }
                            else if (skyDiving || parachuting)
                            {
                                CharacterController controller =
                                    self.CharacterController;
                                if (controller != null && controller.enabled)
                                {
                                    RaycastHit groundHit;
                                    Vector3 origin =
                                        controller.transform.position;
                                    bool foundGround = Physics.Raycast(
                                        origin,
                                        new Vector3(0f, -1f, 0f),
                                        out groundHit,
                                        2048f,
                                        -5,
                                        QueryTriggerInteraction.Ignore);
                                    if (foundGround)
                                    {
                                        bool landed = controller.isGrounded;
                                        float groundDistance = groundHit.distance;
                                        if (!landed && groundDistance > 0f)
                                        {
                                            float contactPadding =
                                                controller.skinWidth;
                                            if (contactPadding < 0.05f)
                                            {
                                                contactPadding = 0.05f;
                                            }
                                            float moveDistance =
                                                groundDistance + contactPadding;
                                            float frameStep = deltaTime * 768f;
                                            if (frameStep < 0.5f)
                                            {
                                                frameStep = 0.5f;
                                            }
                                            else if (frameStep > 32f)
                                            {
                                                frameStep = 32f;
                                            }
                                            if (moveDistance > frameStep)
                                            {
                                                moveDistance = frameStep;
                                            }
                                            CollisionFlags collision =
                                                controller.Move(new Vector3(
                                                    0f, -moveDistance, 0f));
                                            landed = (collision
                                                & CollisionFlags.Below) != 0
                                                || controller.isGrounded;
                                        }
                                        if (landed)
                                        {
                                            self.StopParachuting(true);
                                            self.OnLandFinsish();
                                        }
                                    }
                                }
                            }
                        }

                        packedAuxState = (lastTapTick << AuxTickShift)
                            | (auxState & AuxMask);
                        menu.{{SCENE_STATE_FIELD}} = new Vector2(
                            menu.{{SCENE_STATE_FIELD}}.x,
                            -AuxStateMarker - (float)packedAuxState);
                    }
                }
            }
            catch (Exception)
            {
                // Preserve the original update when this feature skips a frame.
            }
            self.EspBaseOnUpdate(gameTime, deltaTime);
        }

        public static float ScatterRate(PlayerAttributes self)
        {
            if (self == null)
            {
                return 0f;
            }
            try
            {
                GameObject driver = GameObject.Find("__esp_driver");
            SceneEditBoxSelectTool menu = driver == null
                ? null
                : (SceneEditBoxSelectTool)driver.GetComponent(typeof(SceneEditBoxSelectTool));
            int state = menu == null ? 0 : (int)menu.{{SCENE_STATE_FIELD}}.x;
            if ((state & NoRecoil) != 0)
            {
                return 0f;
            }
                return self.SkillScatterRate;
            }
            catch (Exception)
            {
                return self.SkillScatterRate;
            }
        }
    }
}
