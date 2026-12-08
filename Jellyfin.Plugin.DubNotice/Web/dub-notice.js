(function () {
    'use strict';

    if (window.__JellyfinDubNoticeLoaded) {
        return;
    }
    window.__JellyfinDubNoticeLoaded = true;

    const TICKS_PER_SECOND = 10000000;
    const originalFetch = typeof window.fetch === 'function' ? window.fetch.bind(window) : null;

    const state = {
        currentItemId: null,
        currentMediaSourceId: null,
        currentAudioStreamIndex: null,
        playSessionId: null,
        sessionId: null,
        runTimeTicks: null,
        positionTicks: null,
        serverId: null,
        activeVideo: null,
        checkCache: new Map(),
        inFlightChecks: new Map(),
        activeResult: null,
        confirmedKeys: new Set(),
        dismissedKeys: new Set(),
        overlayEl: null,
        isOverlayOpen: false,
        sessionSyncInFlight: false,
        lastSessionSyncAt: 0
    };

    function getApiClient() {
        return window.ApiClient || null;
    }

    function buildApiUrl(path) {
        const api = getApiClient();
        if (api && typeof api.getUrl === 'function') {
            return api.getUrl(path);
        }
        const cleanPath = path.startsWith('/') ? path.slice(1) : path;
        return cleanPath;
    }

    function getAuthHeaders() {
        const headers = {
            'Accept': 'application/json'
        };
        const api = getApiClient();
        if (api && typeof api.accessToken === 'function') {
            const token = api.accessToken();
            if (token) {
                const parts = [];
                if (typeof api.appName === 'function' && api.appName()) {
                    parts.push(`Client="${encodeURIComponent(api.appName())}"`);
                }
                if (typeof api.deviceName === 'function' && api.deviceName()) {
                    parts.push(`Device="${encodeURIComponent(api.deviceName())}"`);
                }
                if (typeof api.deviceId === 'function' && api.deviceId()) {
                    parts.push(`DeviceId="${encodeURIComponent(api.deviceId())}"`);
                }
                if (typeof api.appVersion === 'function' && api.appVersion()) {
                    parts.push(`Version="${encodeURIComponent(api.appVersion())}"`);
                }
                parts.push(`Token="${encodeURIComponent(token)}"`);
                headers['Authorization'] = `MediaBrowser ${parts.join(', ')}`;
            }
        }
        return headers;
    }

    async function apiFetchJson(path, options) {
        if (!originalFetch) {
            return null;
        }
        const opts = Object.assign({ method: 'GET' }, options || {});
        opts.headers = Object.assign({}, getAuthHeaders(), opts.headers || {});
        const response = await originalFetch(buildApiUrl(path), opts);
        if (!response.ok) {
            return null;
        }
        const contentType = response.headers.get('content-type') || '';
        if (contentType.includes('application/json')) {
            return response.json();
        }
        return null;
    }

    async function apiPost(path) {
        if (!originalFetch) {
            return;
        }
        try {
            await originalFetch(buildApiUrl(path), {
                method: 'POST',
                headers: Object.assign({ 'Content-Type': 'application/json' }, getAuthHeaders())
            });
        } catch (_err) {
            // Best-effort session command.
        }
    }

    function getCheckKey(itemId, audioStreamIndex) {
        return `${itemId}:${audioStreamIndex === null || audioStreamIndex === undefined ? 'auto' : audioStreamIndex}`;
    }

    function getPromptKey(result) {
        if (!result || !result.currentEpisodeId) {
            return null;
        }
        return `${result.currentEpisodeId}:${result.currentLanguageCode || 'unknown'}`;
    }

    function resetEpisodeState(newItemId) {
        if (state.currentItemId && state.currentItemId !== newItemId) {
            closeOverlay();
        }
        state.currentItemId = newItemId || null;
        state.activeResult = null;
        state.runTimeTicks = null;
        state.positionTicks = null;
    }

    function handlePlaybackPayload(url, payload) {
        if (!payload || typeof payload !== 'object') {
            return;
        }

        const lowerUrl = String(url || '').toLowerCase();
        if (lowerUrl.includes('/sessions/playing/stopped')) {
            closeOverlay();
            resetEpisodeState(null);
            state.currentMediaSourceId = null;
            state.currentAudioStreamIndex = null;
            state.playSessionId = null;
            return;
        }

        if (!lowerUrl.includes('/sessions/playing')) {
            return;
        }

        const itemId = payload.ItemId || payload.itemId || null;
        if (itemId && itemId !== state.currentItemId) {
            resetEpisodeState(itemId);
        }

        if (payload.MediaSourceId !== undefined || payload.mediaSourceId !== undefined) {
            state.currentMediaSourceId = payload.MediaSourceId || payload.mediaSourceId || state.currentMediaSourceId;
        }
        if (payload.PlaySessionId !== undefined || payload.playSessionId !== undefined) {
            state.playSessionId = payload.PlaySessionId || payload.playSessionId || state.playSessionId;
        }
        if (payload.PositionTicks !== undefined || payload.positionTicks !== undefined) {
            const ticks = payload.PositionTicks ?? payload.positionTicks;
            if (typeof ticks === 'number' && Number.isFinite(ticks)) {
                state.positionTicks = ticks;
            }
        }

        const incomingAudioIndex = payload.AudioStreamIndex !== undefined
            ? payload.AudioStreamIndex
            : payload.audioStreamIndex;

        const audioChanged = incomingAudioIndex !== undefined &&
            incomingAudioIndex !== null &&
            incomingAudioIndex !== state.currentAudioStreamIndex;

        if (incomingAudioIndex !== undefined && incomingAudioIndex !== null) {
            state.currentAudioStreamIndex = incomingAudioIndex;
        }

        if (itemId && (audioChanged || !state.activeResult)) {
            requestDubCheck(itemId, state.currentAudioStreamIndex, state.currentMediaSourceId);
        }
    }

    function tryParseBody(body) {
        if (!body) {
            return null;
        }
        if (typeof body === 'string') {
            try {
                return JSON.parse(body);
            } catch (_err) {
                return null;
            }
        }
        return null;
    }

    function installNetworkListeners() {
        if (originalFetch) {
            window.fetch = function (input, init) {
                try {
                    const url = typeof input === 'string' ? input : (input && input.url) || '';
                    if (url.toLowerCase().includes('/sessions/playing')) {
                        const body = init && init.body ? tryParseBody(init.body) : null;
                        if (body) {
                            handlePlaybackPayload(url, body);
                        }
                    }
                } catch (_err) {
                    // Never interfere with Jellyfin's fetch calls.
                }
                return originalFetch.apply(this, arguments);
            };
        }

        const origOpen = XMLHttpRequest.prototype.open;
        const origSend = XMLHttpRequest.prototype.send;

        XMLHttpRequest.prototype.open = function (_method, url) {
            this.__dubNoticeUrl = url;
            return origOpen.apply(this, arguments);
        };

        XMLHttpRequest.prototype.send = function (body) {
            try {
                const url = String(this.__dubNoticeUrl || '');
                if (url.toLowerCase().includes('/sessions/playing')) {
                    const parsed = tryParseBody(body);
                    if (parsed) {
                        handlePlaybackPayload(url, parsed);
                    }
                }
            } catch (_err) {
                // Never interfere with Jellyfin's XHR calls.
            }
            return origSend.apply(this, arguments);
        };
    }

    async function syncSessionFromServer(force) {
        const now = Date.now();
        if (state.sessionSyncInFlight || (!force && now - state.lastSessionSyncAt < 3000)) {
            return;
        }

        const api = getApiClient();
        if (!api) {
            return;
        }

        state.sessionSyncInFlight = true;
        state.lastSessionSyncAt = now;

        try {
            const deviceId = typeof api.deviceId === 'function' ? api.deviceId() : null;
            const query = deviceId ? `Sessions?DeviceId=${encodeURIComponent(deviceId)}` : 'Sessions?ActiveWithinSeconds=120';
            const sessions = await apiFetchJson(query);
            if (!Array.isArray(sessions) || sessions.length === 0) {
                return;
            }

            const userId = typeof api.getCurrentUserId === 'function' ? api.getCurrentUserId() : null;
            const session = sessions.find(s =>
                s.NowPlayingItem &&
                (!deviceId || s.DeviceId === deviceId) &&
                (!userId || s.UserId === userId)
            ) || sessions.find(s => s.NowPlayingItem);

            if (!session || !session.NowPlayingItem) {
                return;
            }

            state.sessionId = session.Id || state.sessionId;
            state.serverId = session.ServerId || (typeof api.serverId === 'function' ? api.serverId() : state.serverId);

            const item = session.NowPlayingItem;
            if (item.Type !== 'Episode') {
                return;
            }

            if (item.Id && item.Id !== state.currentItemId) {
                resetEpisodeState(item.Id);
            }

            if (typeof item.RunTimeTicks === 'number' && item.RunTimeTicks > 0) {
                state.runTimeTicks = item.RunTimeTicks;
            }

            if (session.PlayState) {
                if (typeof session.PlayState.AudioStreamIndex === 'number') {
                    state.currentAudioStreamIndex = session.PlayState.AudioStreamIndex;
                }
                if (session.PlayState.MediaSourceId) {
                    state.currentMediaSourceId = session.PlayState.MediaSourceId;
                }
                if (typeof session.PlayState.PositionTicks === 'number') {
                    state.positionTicks = session.PlayState.PositionTicks;
                }
            }

            if (state.currentItemId) {
                await requestDubCheck(state.currentItemId, state.currentAudioStreamIndex, state.currentMediaSourceId);
            }
        } catch (_err) {
            // Ignore transient session lookup failures.
        } finally {
            state.sessionSyncInFlight = false;
        }
    }

    async function requestDubCheck(itemId, audioStreamIndex, mediaSourceId) {
        if (!itemId) {
            return null;
        }

        const key = getCheckKey(itemId, audioStreamIndex);
        if (state.checkCache.has(key)) {
            const cached = state.checkCache.get(key);
            if (itemId === state.currentItemId) {
                state.activeResult = cached;
            }
            return cached;
        }

        if (state.inFlightChecks.has(key)) {
            return state.inFlightChecks.get(key);
        }

        const params = new URLSearchParams({ itemId: itemId });
        if (audioStreamIndex !== null && audioStreamIndex !== undefined) {
            params.set('audioStreamIndex', String(audioStreamIndex));
        }
        if (mediaSourceId) {
            params.set('mediaSourceId', String(mediaSourceId));
        }

        const promise = apiFetchJson(`DubNotice/Check?${params.toString()}`)
            .then(result => {
                if (result) {
                    state.checkCache.set(key, result);
                    if (itemId === state.currentItemId) {
                        state.activeResult = result;
                    }
                }
                return result;
            })
            .catch(() => null)
            .finally(() => {
                state.inFlightChecks.delete(key);
            });

        state.inFlightChecks.set(key, promise);
        return promise;
    }

    function isUpNextDialogVisible() {
        const containers = document.querySelectorAll('.upNextContainer, .upNextDialog');
        for (const el of containers) {
            if (!el.classList.contains('hide') && !el.classList.contains('upNextDialog-hidden') && el.offsetParent !== null) {
                return true;
            }
        }
        return false;
    }

    function dismissNativeUpNextDialog() {
        const hideButtons = document.querySelectorAll('.upNextContainer .btnHide, .upNextDialog .btnHide, .upNextDialog-hide');
        hideButtons.forEach(btn => {
            try {
                btn.click();
            } catch (_err) {
                // Ignore click errors.
            }
        });

        document.querySelectorAll('.upNextContainer').forEach(container => {
            container.classList.add('hide', 'upNextDialog-hidden');
        });
    }

    function computeRemainingSeconds(video) {
        if (!video) {
            return null;
        }

        const duration = Number.isFinite(video.duration) && video.duration > 0 ? video.duration : null;
        const currentTime = Number.isFinite(video.currentTime) ? video.currentTime : 0;

        if (state.runTimeTicks && state.runTimeTicks > 0) {
            const totalSeconds = state.runTimeTicks / TICKS_PER_SECOND;
            if (duration && Math.abs(duration - totalSeconds) < 10) {
                return Math.max(0, duration - currentTime);
            }
            if (state.positionTicks && state.positionTicks > 0) {
                const sessionSeconds = state.positionTicks / TICKS_PER_SECOND;
                return Math.max(0, totalSeconds - Math.max(sessionSeconds, currentTime));
            }
        }

        if (duration) {
            return Math.max(0, duration - currentTime);
        }

        return null;
    }

    function evaluateTrigger(video) {
        const result = state.activeResult;
        if (!result || !result.shouldNotify || state.isOverlayOpen) {
            return;
        }

        const promptKey = getPromptKey(result);
        if (!promptKey || state.confirmedKeys.has(promptKey) || state.dismissedKeys.has(promptKey)) {
            return;
        }

        if (result.interceptUpNextDialog && isUpNextDialogVisible()) {
            showOverlay(result, video);
            return;
        }

        if (!video || video.paused || video.ended) {
            return;
        }

        const remaining = computeRemainingSeconds(video);
        if (remaining === null || remaining <= 0) {
            return;
        }

        const totalDuration = Number.isFinite(video.duration) && video.duration > 0
            ? video.duration
            : (state.runTimeTicks ? state.runTimeTicks / TICKS_PER_SECOND : 60);

        const configuredTrigger = result.triggerSecondsBeforeEnd || 15;
        const effectiveTrigger = Math.min(configuredTrigger, Math.max(3, totalDuration * 0.25));

        if (remaining <= effectiveTrigger) {
            showOverlay(result, video);
        }
    }

    function getMountTarget() {
        return document.fullscreenElement || document.body;
    }

    function showOverlay(result, video) {
        if (state.isOverlayOpen) {
            return;
        }

        dismissNativeUpNextDialog();

        if (video && !video.paused) {
            try {
                video.pause();
            } catch (_err) {
                // Ignore pause errors.
            }
        }

        const backdrop = document.createElement('div');
        backdrop.className = 'dub-notice-backdrop';
        backdrop.setAttribute('role', 'dialog');
        backdrop.setAttribute('aria-modal', 'true');
        backdrop.setAttribute('aria-labelledby', 'dub-notice-title');

        const dialog = document.createElement('div');
        dialog.className = 'dub-notice-dialog dialog';

        const header = document.createElement('div');
        header.className = 'dub-notice-header';

        const eyebrow = document.createElement('span');
        eyebrow.className = 'dub-notice-eyebrow';
        eyebrow.textContent = result.seriesName ? `${result.seriesName}` : 'Next Episode';

        const title = document.createElement('h2');
        title.id = 'dub-notice-title';
        title.className = 'dub-notice-title';
        title.textContent = result.noticeTitle || 'Dub Language Unavailable';

        header.appendChild(eyebrow);
        header.appendChild(title);
        dialog.appendChild(header);

        if (result.nextEpisodeDisplayName) {
            const episodeLine = document.createElement('div');
            episodeLine.className = 'dub-notice-episode';
            episodeLine.textContent = `Up Next: ${result.nextEpisodeDisplayName}`;
            dialog.appendChild(episodeLine);
        }

        const message = document.createElement('p');
        message.className = 'dub-notice-message';
        message.textContent = result.noticeMessage || '';
        dialog.appendChild(message);

        if (result.showAvailableLanguages) {
            const langsContainer = document.createElement('div');
            langsContainer.className = 'dub-notice-languages';

            if (result.currentLanguageName) {
                const missingChip = document.createElement('span');
                missingChip.className = 'dub-notice-lang-chip dub-notice-lang-chip--missing';
                missingChip.textContent = `Missing: ${result.currentLanguageName}`;
                langsContainer.appendChild(missingChip);
            }

            if (Array.isArray(result.availableLanguages) && result.availableLanguages.length > 0) {
                result.availableLanguages.forEach(lang => {
                    const chip = document.createElement('span');
                    chip.className = 'dub-notice-lang-chip dub-notice-lang-chip--available';
                    chip.textContent = lang.name || lang.code;
                    langsContainer.appendChild(chip);
                });
            }

            dialog.appendChild(langsContainer);
        }

        const actions = document.createElement('div');
        actions.className = 'dub-notice-actions';

        const continueBtn = document.createElement('button');
        continueBtn.type = 'button';
        continueBtn.className = 'raised emby-button button-submit dub-notice-btn dub-notice-btn-continue';
        continueBtn.textContent = result.continueButtonText || 'Ja ich möchte weiter, schauen';

        const declineBtn = document.createElement('button');
        declineBtn.type = 'button';
        declineBtn.className = 'raised emby-button dub-notice-btn dub-notice-btn-decline';
        declineBtn.textContent = result.declineButtonText || 'Nein, danke';

        continueBtn.addEventListener('click', () => handleContinue(result, video));
        declineBtn.addEventListener('click', () => handleDecline(result, video));

        actions.appendChild(continueBtn);
        actions.appendChild(declineBtn);
        dialog.appendChild(actions);

        backdrop.appendChild(dialog);
        getMountTarget().appendChild(backdrop);

        state.overlayEl = backdrop;
        state.isOverlayOpen = true;

        requestAnimationFrame(() => {
            try {
                continueBtn.focus();
            } catch (_err) {
                // Ignore focus error.
            }
        });
    }

    function closeOverlay() {
        if (state.overlayEl && state.overlayEl.parentNode) {
            state.overlayEl.parentNode.removeChild(state.overlayEl);
        }
        state.overlayEl = null;
        state.isOverlayOpen = false;
    }

    async function handleContinue(result, video) {
        const promptKey = getPromptKey(result);
        if (promptKey) {
            state.confirmedKeys.add(promptKey);
        }
        closeOverlay();

        const nextTrackBtn = document.querySelector('.btnNextTrack');
        if (nextTrackBtn && !nextTrackBtn.disabled && nextTrackBtn.offsetParent !== null) {
            nextTrackBtn.click();
            return;
        }

        if (!state.sessionId) {
            await syncSessionFromServer(true);
        }

        if (state.sessionId && result.nextEpisodeId) {
            await apiPost(`Sessions/${encodeURIComponent(state.sessionId)}/Playing?PlayCommand=PlayNow&ItemIds=${encodeURIComponent(result.nextEpisodeId)}`);
            return;
        }

        if (video) {
            try {
                await video.play();
            } catch (_err) {
                // Ignore play errors.
            }
        }
    }

    async function handleDecline(result, video) {
        const promptKey = getPromptKey(result);
        if (promptKey) {
            state.dismissedKeys.add(promptKey);
        }
        closeOverlay();

        if (video) {
            try {
                video.pause();
            } catch (_err) {
                // Ignore pause errors.
            }
        }

        if (document.fullscreenElement && typeof document.exitFullscreen === 'function') {
            try {
                await document.exitFullscreen();
            } catch (_err) {
                // Ignore fullscreen exit errors.
            }
        }

        const stopBtn = document.querySelector('.btnStop');
        if (stopBtn && stopBtn.offsetParent !== null) {
            stopBtn.click();
        } else {
            if (!state.sessionId) {
                await syncSessionFromServer(true);
            }
            if (state.sessionId) {
                await apiPost(`Sessions/${encodeURIComponent(state.sessionId)}/Playing/Stop`);
            } else {
                await apiPost('Sessions/Playing/Stopped');
            }
        }

        if (result.seriesId) {
            navigateToSeries(result.seriesId);
        }
    }

    function navigateToSeries(seriesId) {
        const api = getApiClient();
        const serverId = state.serverId || (api && typeof api.serverId === 'function' ? api.serverId() : null);
        const target = `details?id=${encodeURIComponent(seriesId)}${serverId ? `&serverId=${encodeURIComponent(serverId)}` : ''}`;

        const performNavigation = () => {
            if (window.Dashboard && typeof window.Dashboard.navigate === 'function') {
                window.Dashboard.navigate(target);
            } else {
                window.location.hash = `#/${target}`;
            }
        };

        // Delay slightly so Jellyfin's player teardown / history.back() does not override our route.
        setTimeout(performNavigation, 200);
        setTimeout(() => {
            if (!window.location.hash.includes(seriesId)) {
                performNavigation();
            }
        }, 550);
    }

    function attachToVideo(video) {
        if (!video || state.activeVideo === video) {
            return;
        }

        state.activeVideo = video;

        video.addEventListener('loadedmetadata', () => {
            syncSessionFromServer(true);
        });

        video.addEventListener('play', () => {
            if (!state.currentItemId || !state.activeResult) {
                syncSessionFromServer(false);
            }
        });

        video.addEventListener('timeupdate', () => {
            if (!state.currentItemId) {
                syncSessionFromServer(false);
            }
            evaluateTrigger(video);
        });

        video.addEventListener('emptied', () => {
            closeOverlay();
        });

        if (!video.paused) {
            syncSessionFromServer(true);
        }
    }

    function scanDom() {
        const video = document.querySelector('video.htmlvideoplayer, video');
        if (video) {
            attachToVideo(video);
        } else if (state.activeVideo && !document.contains(state.activeVideo)) {
            state.activeVideo = null;
            closeOverlay();
        }

        if (state.activeResult && state.activeResult.shouldNotify && state.activeResult.interceptUpNextDialog && isUpNextDialogVisible()) {
            evaluateTrigger(state.activeVideo);
        }
    }

    function installObservers() {
        const observer = new MutationObserver(() => {
            scanDom();
        });

        if (document.body) {
            observer.observe(document.body, { childList: true, subtree: true });
        } else {
            document.addEventListener('DOMContentLoaded', () => {
                observer.observe(document.body, { childList: true, subtree: true });
                scanDom();
            });
        }

        document.addEventListener('fullscreenchange', () => {
            if (state.isOverlayOpen && state.overlayEl) {
                const target = getMountTarget();
                if (state.overlayEl.parentNode !== target) {
                    target.appendChild(state.overlayEl);
                }
            }
        });

        document.addEventListener('keydown', (e) => {
            if (!state.isOverlayOpen || !state.overlayEl) {
                return;
            }

            const continueBtn = state.overlayEl.querySelector('.dub-notice-btn-continue');
            const declineBtn = state.overlayEl.querySelector('.dub-notice-btn-decline');

            if (e.key === 'ArrowLeft' || e.key === 'ArrowRight') {
                e.preventDefault();
                e.stopPropagation();
                if (document.activeElement === continueBtn && declineBtn) {
                    declineBtn.focus();
                } else if (continueBtn) {
                    continueBtn.focus();
                }
                return;
            }

            // Block player hotkeys (space, k, seek arrows, f) while modal is active.
            if (e.key === ' ' || e.key === 'k' || e.key === 'f' || e.key === 'Escape') {
                e.stopPropagation();
                if (e.key === ' ') {
                    e.preventDefault();
                    if (document.activeElement && typeof document.activeElement.click === 'function') {
                        document.activeElement.click();
                    }
                }
            }
        }, true);
    }

    installNetworkListeners();
    installObservers();
    scanDom();
})();
