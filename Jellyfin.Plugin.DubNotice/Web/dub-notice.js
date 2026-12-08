(function () {
    'use strict';

    if (window.__JellyfinDubNoticeLoaded) {
        return;
    }
    window.__JellyfinDubNoticeLoaded = true;

    const scriptEl = document.currentScript || document.querySelector('script[data-dub-notice="true"]');
    console.info('[DubNotice] Client loaded', {
        href: window.location.href,
        scriptSrc: scriptEl && scriptEl.src ? scriptEl.src : null
    });

    const TICKS_PER_SECOND = 10000000;
    const originalFetch = typeof window.fetch === 'function' ? window.fetch.bind(window) : null;

    const LOCALE_STRINGS = {
        en: {
            eyebrowFallback: 'Next Episode',
            title: 'Dub Language Unavailable',
            upNextLabel: 'Up Next:',
            messageTemplate: 'The next episode ({nextEpisode}) is not available in {currentLanguage}. Available audio languages: {availableLanguages}. Do you want to continue watching anyway?',
            missingBadge: 'Missing: {language}',
            continueButton: 'Yes, continue watching',
            declineButton: 'No, thanks',
            unknownLanguage: 'Unknown'
        },
        de: {
            eyebrowFallback: 'Nächste Folge',
            title: 'Synchronisation nicht verfügbar',
            upNextLabel: 'Nächste Folge:',
            messageTemplate: 'Die nächste Folge ({nextEpisode}) ist nicht auf {currentLanguage} verfügbar. Verfügbare Audiosprachen: {availableLanguages}. Möchtest du trotzdem weiterschauen?',
            missingBadge: 'Fehlt: {language}',
            continueButton: 'Ja, ich möchte weiterschauen',
            declineButton: 'Nein, danke',
            unknownLanguage: 'Unbekannt'
        }
    };

    const BUILTIN_DEFAULTS = {
        title: new Set([
            LOCALE_STRINGS.en.title,
            LOCALE_STRINGS.de.title
        ]),
        messageTemplate: new Set([
            LOCALE_STRINGS.en.messageTemplate,
            LOCALE_STRINGS.de.messageTemplate
        ]),
        continueButton: new Set([
            LOCALE_STRINGS.en.continueButton,
            LOCALE_STRINGS.de.continueButton,
            'Ja ich möchte weiter, schauen'
        ]),
        declineButton: new Set([
            LOCALE_STRINGS.en.declineButton,
            LOCALE_STRINGS.de.declineButton
        ])
    };

    const GERMAN_LANGUAGE_NAMES = {
        ara: 'Arabisch',
        arabic: 'Arabisch',
        bod: 'Tibetisch',
        tibetan: 'Tibetisch',
        bul: 'Bulgarisch',
        bulgarian: 'Bulgarisch',
        ces: 'Tschechisch',
        czech: 'Tschechisch',
        cym: 'Walisisch',
        welsh: 'Walisisch',
        dan: 'Dänisch',
        danish: 'Dänisch',
        deu: 'Deutsch',
        german: 'Deutsch',
        ell: 'Griechisch',
        greek: 'Griechisch',
        eng: 'Englisch',
        english: 'Englisch',
        eus: 'Baskisch',
        basque: 'Baskisch',
        fas: 'Persisch',
        persian: 'Persisch',
        fin: 'Finnisch',
        finnish: 'Finnisch',
        fra: 'Französisch',
        french: 'Französisch',
        heb: 'Hebräisch',
        hebrew: 'Hebräisch',
        hin: 'Hindi',
        hindi: 'Hindi',
        hrv: 'Kroatisch',
        croatian: 'Kroatisch',
        hun: 'Ungarisch',
        hungarian: 'Ungarisch',
        hye: 'Armenisch',
        armenian: 'Armenisch',
        ind: 'Indonesisch',
        indonesian: 'Indonesisch',
        isl: 'Isländisch',
        icelandic: 'Isländisch',
        ita: 'Italienisch',
        italian: 'Italienisch',
        jpn: 'Japanisch',
        japanese: 'Japanisch',
        kat: 'Georgisch',
        georgian: 'Georgisch',
        kor: 'Koreanisch',
        korean: 'Koreanisch',
        lat: 'Latein',
        latin: 'Latein',
        mkd: 'Mazedonisch',
        macedonian: 'Mazedonisch',
        mri: 'Maori',
        maori: 'Maori',
        msa: 'Malaiisch',
        malay: 'Malaiisch',
        mya: 'Birmanisch',
        burmese: 'Birmanisch',
        nld: 'Niederländisch',
        dutch: 'Niederländisch',
        nor: 'Norwegisch',
        norwegian: 'Norwegisch',
        pol: 'Polnisch',
        polish: 'Polnisch',
        por: 'Portugiesisch',
        portuguese: 'Portugiesisch',
        ron: 'Rumänisch',
        romanian: 'Rumänisch',
        rus: 'Russisch',
        russian: 'Russisch',
        slk: 'Slowakisch',
        slovak: 'Slowakisch',
        slv: 'Slowenisch',
        slovenian: 'Slowenisch',
        spa: 'Spanisch',
        spanish: 'Spanisch',
        sqi: 'Albanisch',
        albanian: 'Albanisch',
        srp: 'Serbisch',
        serbian: 'Serbisch',
        swe: 'Schwedisch',
        swedish: 'Schwedisch',
        tha: 'Thailändisch',
        thai: 'Thailändisch',
        tur: 'Türkisch',
        turkish: 'Türkisch',
        ukr: 'Ukrainisch',
        ukrainian: 'Ukrainisch',
        vie: 'Vietnamesisch',
        vietnamese: 'Vietnamesisch',
        zho: 'Chinesisch',
        chinese: 'Chinesisch'
    };

    const UP_NEXT_SELECTORS = '.upNextContainer, .upNextDialog, .upNextDialog-buttons, .upNextDialog-start, .upNextContainer .btnStartNow, .upNextDialog .btnStartNow';

    const state = {
        config: { EnableDebugLogging: false, OverlayLanguage: 'Auto', overlayLanguage: 'Auto' },
        configLoaded: false,
        configLoadPromise: null,
        lastThresholdLogAt: 0,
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
        bypassClickInterception: false,
        sessionSyncInFlight: false,
        lastSessionSyncAt: 0
    };

    function logDebug(...args) {
        if (!state.config || !(state.config.EnableDebugLogging || state.config.enableDebugLogging)) {
            return;
        }
        console.info('[DubNotice]', ...args);
    }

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

    async function loadConfig(force) {
        if (state.configLoaded && !force) {
            return state.config;
        }
        if (state.configLoadPromise && !force) {
            return state.configLoadPromise;
        }

        const api = getApiClient();
        if (!api || typeof api.accessToken !== 'function' || !api.accessToken()) {
            return state.config;
        }

        const promise = apiFetchJson('DubNotice/Config')
            .then(cfg => {
                if (cfg && typeof cfg === 'object') {
                    const enableDebug = Boolean(
                        cfg.EnableDebugLogging !== undefined
                            ? cfg.EnableDebugLogging
                            : cfg.enableDebugLogging
                    );
                    const overlayLanguage = pickProp(cfg, 'overlayLanguage', 'OverlayLanguage') || 'Auto';
                    state.config = Object.assign({}, cfg, {
                        EnableDebugLogging: enableDebug,
                        enableDebugLogging: enableDebug,
                        OverlayLanguage: overlayLanguage,
                        overlayLanguage: overlayLanguage
                    });
                    state.configLoaded = true;
                    logDebug('Loaded config', state.config);
                }
                return state.config;
            })
            .catch(() => state.config)
            .finally(() => {
                if (state.configLoadPromise === promise) {
                    state.configLoadPromise = null;
                }
            });

        state.configLoadPromise = promise;
        return promise;
    }

    function pickProp(obj, camelKey, pascalKey) {
        return obj[camelKey] !== undefined ? obj[camelKey] : obj[pascalKey];
    }

    function normalizeCheckResult(raw) {
        if (!raw || typeof raw !== 'object') {
            return null;
        }

        const rawLanguages = pickProp(raw, 'availableLanguages', 'AvailableLanguages');
        const availableLanguages = Array.isArray(rawLanguages)
            ? rawLanguages
                .filter(lang => lang && typeof lang === 'object')
                .map(lang => ({
                    code: pickProp(lang, 'code', 'Code') || '',
                    name: pickProp(lang, 'name', 'Name') || ''
                }))
            : [];

        const rawTrigger = pickProp(raw, 'triggerSecondsBeforeEnd', 'TriggerSecondsBeforeEnd');
        const triggerSecondsBeforeEnd = typeof rawTrigger === 'number' && Number.isFinite(rawTrigger)
            ? rawTrigger
            : 0;

        return {
            shouldNotify: Boolean(pickProp(raw, 'shouldNotify', 'ShouldNotify')),
            reason: pickProp(raw, 'reason', 'Reason') ?? null,
            currentEpisodeId: pickProp(raw, 'currentEpisodeId', 'CurrentEpisodeId') ?? null,
            seriesId: pickProp(raw, 'seriesId', 'SeriesId') ?? null,
            seriesName: pickProp(raw, 'seriesName', 'SeriesName') ?? null,
            currentLanguageCode: pickProp(raw, 'currentLanguageCode', 'CurrentLanguageCode') ?? null,
            currentLanguageName: pickProp(raw, 'currentLanguageName', 'CurrentLanguageName') ?? null,
            nextEpisodeId: pickProp(raw, 'nextEpisodeId', 'NextEpisodeId') ?? null,
            nextEpisodeCode: pickProp(raw, 'nextEpisodeCode', 'NextEpisodeCode') ?? null,
            nextEpisodeTitle: pickProp(raw, 'nextEpisodeTitle', 'NextEpisodeTitle') ?? null,
            nextEpisodeDisplayName: pickProp(raw, 'nextEpisodeDisplayName', 'NextEpisodeDisplayName') ?? null,
            nextSeasonNumber: pickProp(raw, 'nextSeasonNumber', 'NextSeasonNumber') ?? null,
            nextEpisodeNumber: pickProp(raw, 'nextEpisodeNumber', 'NextEpisodeNumber') ?? null,
            availableLanguages,
            overlayLanguage: pickProp(raw, 'overlayLanguage', 'OverlayLanguage') || 'Auto',
            noticeTitle: pickProp(raw, 'noticeTitle', 'NoticeTitle') || '',
            noticeMessage: pickProp(raw, 'noticeMessage', 'NoticeMessage') || '',
            noticeMessageTemplate: pickProp(raw, 'noticeMessageTemplate', 'NoticeMessageTemplate') || '',
            continueButtonText: pickProp(raw, 'continueButtonText', 'ContinueButtonText') || '',
            declineButtonText: pickProp(raw, 'declineButtonText', 'DeclineButtonText') || '',
            triggerSecondsBeforeEnd,
            interceptUpNextDialog: Boolean(pickProp(raw, 'interceptUpNextDialog', 'InterceptUpNextDialog')),
            showAvailableLanguages: Boolean(pickProp(raw, 'showAvailableLanguages', 'ShowAvailableLanguages'))
        };
    }

    function detectAutoLocale() {
        const candidates = [];
        try {
            if (window.Globalize && typeof window.Globalize.getCurrentCulture === 'function') {
                candidates.push(window.Globalize.getCurrentCulture());
            }
        } catch (_err) {
            // Ignore Globalize errors.
        }
        if (document.documentElement && document.documentElement.lang) {
            candidates.push(document.documentElement.lang);
        }
        if (typeof navigator !== 'undefined') {
            if (navigator.language) {
                candidates.push(navigator.language);
            }
            if (Array.isArray(navigator.languages) && navigator.languages.length > 0) {
                candidates.push(navigator.languages[0]);
            }
        }

        for (const candidate of candidates) {
            if (typeof candidate === 'string' && candidate.trim()) {
                return candidate.trim().toLowerCase().startsWith('de') ? 'de' : 'en';
            }
        }
        return 'en';
    }

    function resolveOverlayLocale(result) {
        const configured = (result && result.overlayLanguage) ||
            (state.config && (state.config.overlayLanguage || state.config.OverlayLanguage)) ||
            'Auto';
        const lower = String(configured).trim().toLowerCase();
        if (lower === 'german' || lower === 'de' || lower === 'deu' || lower === 'ger' || lower === 'deutsch') {
            return 'de';
        }
        if (lower === 'english' || lower === 'en' || lower === 'eng' || lower === 'englisch') {
            return 'en';
        }
        return detectAutoLocale();
    }

    function localizeLanguageName(code, name, locale) {
        const fallback = name || code || LOCALE_STRINGS[locale].unknownLanguage;
        if (locale !== 'de') {
            return fallback;
        }

        const codeKey = typeof code === 'string' ? code.trim().toLowerCase() : '';
        if (codeKey && GERMAN_LANGUAGE_NAMES[codeKey]) {
            return GERMAN_LANGUAGE_NAMES[codeKey];
        }

        const nameKey = typeof name === 'string' ? name.trim().toLowerCase() : '';
        if (nameKey && GERMAN_LANGUAGE_NAMES[nameKey]) {
            return GERMAN_LANGUAGE_NAMES[nameKey];
        }

        if (codeKey && typeof Intl !== 'undefined' && typeof Intl.DisplayNames === 'function') {
            try {
                const dn = new Intl.DisplayNames(['de'], { type: 'language' });
                const resolved = dn.of(codeKey);
                if (resolved && resolved.toLowerCase() !== codeKey) {
                    return resolved.charAt(0).toUpperCase() + resolved.slice(1);
                }
            } catch (_err) {
                // Ignore Intl.DisplayNames errors for non-standard codes.
            }
        }

        return fallback;
    }

    function isAutoOrBuiltin(value, builtinSet) {
        if (!value || typeof value !== 'string') {
            return true;
        }
        const trimmed = value.trim();
        if (!trimmed || trimmed.toLowerCase() === 'auto') {
            return true;
        }
        return builtinSet ? builtinSet.has(trimmed) : false;
    }

    function formatTemplate(template, vars) {
        return template
            .replace(/\{seriesName\}/g, vars.seriesName)
            .replace(/\{nextEpisode\}/g, vars.nextEpisode)
            .replace(/\{currentLanguage\}/g, vars.currentLanguage)
            .replace(/\{availableLanguages\}/g, vars.availableLanguages);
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
            logDebug('Intercepted /sessions/playing/stopped', { url, payload });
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

        if (!state.configLoaded) {
            loadConfig(false);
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

        logDebug('Intercepted /sessions/playing payload', {
            url,
            itemId,
            audioStreamIndex: state.currentAudioStreamIndex,
            incomingAudioIndex,
            audioChanged,
            mediaSourceId: state.currentMediaSourceId,
            positionTicks: state.positionTicks
        });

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
            await loadConfig(false);

            const deviceId = typeof api.deviceId === 'function' ? api.deviceId() : null;
            const query = deviceId ? `Sessions?DeviceId=${encodeURIComponent(deviceId)}` : 'Sessions?ActiveWithinSeconds=120';
            const sessions = await apiFetchJson(query);
            if (!Array.isArray(sessions) || sessions.length === 0) {
                logDebug('Sessions polling sync: no active sessions returned', { query });
                return;
            }

            const userId = typeof api.getCurrentUserId === 'function' ? api.getCurrentUserId() : null;
            const session = sessions.find(s =>
                s.NowPlayingItem &&
                (!deviceId || s.DeviceId === deviceId) &&
                (!userId || s.UserId === userId)
            ) || sessions.find(s => s.NowPlayingItem);

            if (!session || !session.NowPlayingItem) {
                logDebug('Sessions polling sync: no session with NowPlayingItem', { sessionCount: sessions.length });
                return;
            }

            state.sessionId = session.Id || state.sessionId;
            state.serverId = session.ServerId || (typeof api.serverId === 'function' ? api.serverId() : state.serverId);

            const item = session.NowPlayingItem;
            if (item.Type !== 'Episode') {
                logDebug('Sessions polling sync: skipping non-episode item', { itemId: item.Id, type: item.Type, name: item.Name });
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

            logDebug('Sessions polling sync', {
                sessionId: state.sessionId,
                itemId: state.currentItemId,
                seriesName: item.SeriesName,
                episodeName: item.Name,
                audioStreamIndex: state.currentAudioStreamIndex,
                mediaSourceId: state.currentMediaSourceId,
                runTimeTicks: state.runTimeTicks,
                positionTicks: state.positionTicks
            });

            if (state.currentItemId) {
                await requestDubCheck(state.currentItemId, state.currentAudioStreamIndex, state.currentMediaSourceId);
            }
        } catch (err) {
            logDebug('Sessions polling sync error', err);
        } finally {
            state.sessionSyncInFlight = false;
        }
    }

    async function requestDubCheck(itemId, audioStreamIndex, mediaSourceId) {
        if (!itemId) {
            return null;
        }

        await loadConfig(false);

        const key = getCheckKey(itemId, audioStreamIndex);
        if (state.checkCache.has(key)) {
            const cached = state.checkCache.get(key);
            if (itemId === state.currentItemId) {
                state.activeResult = cached;
            }
            logDebug('DubNotice/Check cache hit', { key, result: cached });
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

        const requestPath = `DubNotice/Check?${params.toString()}`;
        logDebug('Requesting /DubNotice/Check', {
            path: requestPath,
            itemId,
            audioStreamIndex,
            mediaSourceId
        });

        const promise = apiFetchJson(requestPath)
            .then(rawResult => {
                const result = normalizeCheckResult(rawResult);
                logDebug('Received /DubNotice/Check response', {
                    key,
                    shouldNotify: result ? result.shouldNotify : null,
                    reason: result ? result.reason : null,
                    currentLanguageCode: result ? result.currentLanguageCode : null,
                    nextEpisodeId: result ? result.nextEpisodeId : null,
                    nextEpisodeDisplayName: result ? result.nextEpisodeDisplayName : null,
                    availableLanguages: result
                        ? result.availableLanguages
                            .map(l => (l.name && l.code ? `${l.name} (${l.code})` : (l.name || l.code)))
                            .filter(Boolean)
                            .join(', ')
                        : '',
                    result
                });
                if (result) {
                    state.checkCache.set(key, result);
                    if (itemId === state.currentItemId) {
                        state.activeResult = result;
                        if (result.shouldNotify) {
                            evaluateTrigger(state.activeVideo);
                        }
                    }
                }
                return result;
            })
            .catch(err => {
                logDebug('Failed /DubNotice/Check request', { key, error: err });
                return null;
            })
            .finally(() => {
                state.inFlightChecks.delete(key);
            });

        state.inFlightChecks.set(key, promise);
        return promise;
    }

    function isElementVisible(el) {
        if (!el || !el.isConnected) {
            return false;
        }
        let node = el;
        while (node && node.nodeType === 1) {
            if (node.classList && (node.classList.contains('hide') || node.classList.contains('upNextDialog-hidden'))) {
                return false;
            }
            const style = window.getComputedStyle(node);
            if (!style || style.display === 'none' || style.visibility === 'hidden') {
                return false;
            }
            if (node === document.body) {
                break;
            }
            node = node.parentElement;
        }
        return true;
    }

    function isUpNextDialogVisible() {
        const candidates = document.querySelectorAll(UP_NEXT_SELECTORS);
        for (const el of candidates) {
            if (isElementVisible(el)) {
                return true;
            }
        }
        return false;
    }

    function dismissNativeUpNextDialog() {
        const hideButtons = document.querySelectorAll('.upNextContainer .btnHide, .upNextDialog .btnHide, .upNextDialog-hide');
        const containers = document.querySelectorAll('.upNextContainer, .upNextDialog');
        if (hideButtons.length > 0 || containers.length > 0) {
            logDebug('Dismissing native Up Next dialog', {
                hideButtonCount: hideButtons.length,
                containerCount: containers.length
            });
        }

        hideButtons.forEach(btn => {
            try {
                btn.click();
            } catch (_err) {
                // Ignore click errors.
            }
        });

        containers.forEach(container => {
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
            logDebug('Up Next dialog detected; intercepting with Dub Notice overlay', {
                currentEpisodeId: result.currentEpisodeId,
                nextEpisodeId: result.nextEpisodeId
            });
            showOverlay(result, video, 'up_next_interception');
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
        const shouldTrigger = remaining <= effectiveTrigger;

        const now = Date.now();
        if (shouldTrigger || now - state.lastThresholdLogAt >= 5000) {
            state.lastThresholdLogAt = now;
            logDebug('Remaining-time threshold check', {
                remainingSeconds: Number(remaining.toFixed(2)),
                effectiveTriggerSeconds: Number(effectiveTrigger.toFixed(2)),
                configuredTriggerSeconds: configuredTrigger,
                totalDurationSeconds: Number(totalDuration.toFixed(2)),
                triggered: shouldTrigger
            });
        }

        if (shouldTrigger) {
            showOverlay(result, video, 'remaining_time_threshold');
        }
    }

    function getMountTarget() {
        return document.fullscreenElement || document.body;
    }

    function showOverlay(result, video, triggerSource) {
        if (state.isOverlayOpen) {
            return;
        }

        const locale = resolveOverlayLocale(result);
        const strings = LOCALE_STRINGS[locale] || LOCALE_STRINGS.en;

        const localizedCurrentLanguage = localizeLanguageName(
            result.currentLanguageCode,
            result.currentLanguageName,
            locale
        );

        const localizedAvailableLanguages = Array.isArray(result.availableLanguages)
            ? result.availableLanguages.map(lang => ({
                code: lang.code,
                name: localizeLanguageName(lang.code, lang.name, locale)
            }))
            : [];

        const availableLanguagesText = localizedAvailableLanguages.length > 0
            ? localizedAvailableLanguages.map(l => l.name || l.code).filter(Boolean).join(', ')
            : strings.unknownLanguage;

        const templateVars = {
            seriesName: result.seriesName || '',
            nextEpisode: result.nextEpisodeDisplayName || result.nextEpisodeCode || result.nextEpisodeTitle || '',
            currentLanguage: localizedCurrentLanguage,
            availableLanguages: availableLanguagesText
        };

        const rawTitle = result.noticeTitle || (state.config && (state.config.noticeTitle || state.config.NoticeTitle)) || '';
        const resolvedTitle = isAutoOrBuiltin(rawTitle, BUILTIN_DEFAULTS.title)
            ? strings.title
            : rawTitle.trim();

        const rawTemplate = result.noticeMessageTemplate || (state.config && (state.config.noticeMessageTemplate || state.config.NoticeMessageTemplate)) || '';
        const resolvedMessage = isAutoOrBuiltin(rawTemplate, BUILTIN_DEFAULTS.messageTemplate)
            ? formatTemplate(strings.messageTemplate, templateVars)
            : formatTemplate(rawTemplate.trim(), templateVars);

        const rawContinue = result.continueButtonText || (state.config && (state.config.continueButtonText || state.config.ContinueButtonText)) || '';
        const resolvedContinue = isAutoOrBuiltin(rawContinue, BUILTIN_DEFAULTS.continueButton)
            ? strings.continueButton
            : rawContinue.trim();

        const rawDecline = result.declineButtonText || (state.config && (state.config.declineButtonText || state.config.DeclineButtonText)) || '';
        const resolvedDecline = isAutoOrBuiltin(rawDecline, BUILTIN_DEFAULTS.declineButton)
            ? strings.declineButton
            : rawDecline.trim();

        logDebug('Opening Dub Notice overlay', {
            triggerSource: triggerSource || 'unknown',
            overlayLocale: locale,
            currentEpisodeId: result.currentEpisodeId,
            nextEpisodeId: result.nextEpisodeId,
            nextEpisodeDisplayName: result.nextEpisodeDisplayName,
            currentLanguage: localizedCurrentLanguage,
            availableLanguages: localizedAvailableLanguages
        });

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
        eyebrow.textContent = result.seriesName ? `${result.seriesName}` : strings.eyebrowFallback;

        const title = document.createElement('h2');
        title.id = 'dub-notice-title';
        title.className = 'dub-notice-title';
        title.textContent = resolvedTitle;

        header.appendChild(eyebrow);
        header.appendChild(title);
        dialog.appendChild(header);

        if (result.nextEpisodeDisplayName) {
            const episodeLine = document.createElement('div');
            episodeLine.className = 'dub-notice-episode';
            episodeLine.textContent = `${strings.upNextLabel} ${result.nextEpisodeDisplayName}`;
            dialog.appendChild(episodeLine);
        }

        const message = document.createElement('p');
        message.className = 'dub-notice-message';
        message.textContent = resolvedMessage;
        dialog.appendChild(message);

        if (result.showAvailableLanguages) {
            const langsContainer = document.createElement('div');
            langsContainer.className = 'dub-notice-languages';

            if (localizedCurrentLanguage) {
                const missingChip = document.createElement('span');
                missingChip.className = 'dub-notice-lang-chip dub-notice-lang-chip--missing';
                missingChip.textContent = strings.missingBadge.replace(/\{language\}/g, localizedCurrentLanguage);
                langsContainer.appendChild(missingChip);
            }

            if (localizedAvailableLanguages.length > 0) {
                localizedAvailableLanguages.forEach(lang => {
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
        continueBtn.textContent = resolvedContinue;

        const declineBtn = document.createElement('button');
        declineBtn.type = 'button';
        declineBtn.className = 'raised emby-button dub-notice-btn dub-notice-btn-decline';
        declineBtn.textContent = resolvedDecline;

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
        logDebug('Continue button clicked', {
            currentEpisodeId: result.currentEpisodeId,
            nextEpisodeId: result.nextEpisodeId,
            sessionId: state.sessionId
        });

        const promptKey = getPromptKey(result);
        if (promptKey) {
            state.confirmedKeys.add(promptKey);
        }
        closeOverlay();

        const nextTrackBtn = document.querySelector('.btnNextTrack');
        if (nextTrackBtn && !nextTrackBtn.disabled && isElementVisible(nextTrackBtn)) {
            logDebug('Continue action: clicking .btnNextTrack');
            state.bypassClickInterception = true;
            try {
                nextTrackBtn.click();
            } finally {
                state.bypassClickInterception = false;
            }
            return;
        }

        if (!state.sessionId) {
            await syncSessionFromServer(true);
        }

        if (state.sessionId && result.nextEpisodeId) {
            logDebug('Continue action: posting PlayNow to session', {
                sessionId: state.sessionId,
                nextEpisodeId: result.nextEpisodeId
            });
            await apiPost(`Sessions/${encodeURIComponent(state.sessionId)}/Playing?PlayCommand=PlayNow&ItemIds=${encodeURIComponent(result.nextEpisodeId)}`);
            return;
        }

        if (video) {
            logDebug('Continue action: resuming video.play() fallback');
            try {
                await video.play();
            } catch (_err) {
                // Ignore play errors.
            }
        }
    }

    async function handleDecline(result, video) {
        logDebug('Decline button clicked', {
            currentEpisodeId: result.currentEpisodeId,
            seriesId: result.seriesId,
            sessionId: state.sessionId
        });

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
        if (stopBtn && isElementVisible(stopBtn)) {
            logDebug('Decline action: clicking .btnStop');
            stopBtn.click();
        } else {
            if (!state.sessionId) {
                await syncSessionFromServer(true);
            }
            if (state.sessionId) {
                logDebug('Decline action: posting Sessions/.../Playing/Stop', { sessionId: state.sessionId });
                await apiPost(`Sessions/${encodeURIComponent(state.sessionId)}/Playing/Stop`);
            } else {
                logDebug('Decline action: posting Sessions/Playing/Stopped');
                await apiPost('Sessions/Playing/Stopped');
            }
        }

        if (result.seriesId) {
            logDebug('Decline action: navigating to series page', { seriesId: result.seriesId });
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

    function handleInterceptedClick(e) {
        if (state.bypassClickInterception) {
            return;
        }

        const result = state.activeResult;
        if (!result || !result.shouldNotify) {
            return;
        }

        const promptKey = getPromptKey(result);
        if (promptKey && state.confirmedKeys.has(promptKey)) {
            return;
        }

        const target = e.target instanceof Element ? e.target : (e.target && e.target.parentElement);
        if (!target || target.closest('.dub-notice-backdrop')) {
            return;
        }

        if (target.closest('.btnHide, .upNextDialog-hide')) {
            return;
        }

        const nextTrackBtn = target.closest('.btnNextTrack');
        const upNextStartBtn = !nextTrackBtn && (
            target.closest('.upNextDialog-start, .btnStartNow') ||
            (target.closest('.upNextContainer, .upNextDialog') && target.closest('button, [role="button"]'))
        );

        if (!nextTrackBtn && !upNextStartBtn) {
            return;
        }

        e.preventDefault();
        e.stopImmediatePropagation();

        const triggerSource = nextTrackBtn ? 'next_track_click_interception' : 'up_next_start_click_interception';
        logDebug('Intercepted Up Next / Next Track click; opening Dub Notice overlay', {
            triggerSource,
            currentEpisodeId: result.currentEpisodeId,
            nextEpisodeId: result.nextEpisodeId
        });

        if (!state.isOverlayOpen) {
            const video = state.activeVideo || document.querySelector('video.htmlvideoplayer, video');
            showOverlay(result, video, triggerSource);
        }
    }

    function installObservers() {
        const observer = new MutationObserver((mutations) => {
            let hasChildList = false;
            let hasUpNextAttributeMutation = false;

            for (const m of mutations) {
                if (m.type === 'childList') {
                    hasChildList = true;
                    break;
                }
                if (m.type === 'attributes' && m.target instanceof Element) {
                    if (m.target.matches(UP_NEXT_SELECTORS) || m.target.closest('.upNextContainer, .upNextDialog')) {
                        hasUpNextAttributeMutation = true;
                    }
                }
            }

            if (hasChildList) {
                scanDom();
            } else if (hasUpNextAttributeMutation && state.activeResult && state.activeResult.shouldNotify && state.activeResult.interceptUpNextDialog) {
                evaluateTrigger(state.activeVideo);
            }
        });

        const observerOptions = {
            childList: true,
            subtree: true,
            attributes: true,
            attributeFilter: ['class', 'style']
        };

        if (document.body) {
            observer.observe(document.body, observerOptions);
        } else {
            document.addEventListener('DOMContentLoaded', () => {
                observer.observe(document.body, observerOptions);
                scanDom();
            });
        }

        document.addEventListener('click', handleInterceptedClick, true);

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

    loadConfig(false);
    installNetworkListeners();
    installObservers();
    scanDom();
})();
