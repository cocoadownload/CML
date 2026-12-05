(function (window, document) {
    'use strict';

    const PRESETS = {
        amber: { name: 'کهربایی', hex: '#f59e0b' },
        ocean: { name: 'لاجوردی', hex: '#2563eb' },
        emerald: { name: 'زمردی', hex: '#0d9488' },
        indigo: { name: 'بنفش سلطنتی', hex: '#6366f1' },
        rose: { name: 'یاقوتی', hex: '#e11d48' },
        forest: { name: 'سبز مدرن', hex: '#16a34a' }
    };

    const DEFAULTS = {
        mode: 'light',
        preset: 'amber',
        accent: '#f59e0b'
    };

    function isValidHex(hex) {
        return typeof hex === 'string' && /^#[0-9A-Fa-f]{6}$/.test(hex.trim());
    }

    function normalizeHex(hex) {
        return isValidHex(hex) ? hex.trim().toLowerCase() : DEFAULTS.accent;
    }

    function hexToRgb(hex) {
        const clean = normalizeHex(hex).slice(1);
        return {
            r: parseInt(clean.slice(0, 2), 16),
            g: parseInt(clean.slice(2, 4), 16),
            b: parseInt(clean.slice(4, 6), 16)
        };
    }

    function mixHex(hex1, hex2, weight) {
        const a = hexToRgb(hex1);
        const b = hexToRgb(hex2);
        const w = Math.max(0, Math.min(1, weight));
        const r = Math.round(a.r * (1 - w) + b.r * w);
        const g = Math.round(a.g * (1 - w) + b.g * w);
        const bl = Math.round(a.b * (1 - w) + b.b * w);
        return '#' + [r, g, bl].map(v => v.toString(16).padStart(2, '0')).join('');
    }

    function getContrastColor(hex) {
        const { r, g, b } = hexToRgb(hex);
        const toLinear = c => {
            const s = c / 255;
            return s <= 0.03928 ? s / 12.92 : Math.pow((s + 0.055) / 1.055, 2.4);
        };
        const lum = 0.2126 * toLinear(r) + 0.7152 * toLinear(g) + 0.0722 * toLinear(b);
        return lum > 0.45 ? '#0f172a' : '#ffffff';
    }

    function getStorageKey() {
        const userKey = document.documentElement.getAttribute('data-user-key') || 'guest';
        return 'cml_theme_prefs_' + userKey;
    }

    function readStoredPrefs() {
        try {
            const raw = window.localStorage.getItem(getStorageKey()) || window.localStorage.getItem('cml_theme_prefs_last');
            if (!raw) return null;
            const parsed = JSON.parse(raw);
            if (!parsed || typeof parsed !== 'object') return null;
            return {
                mode: parsed.mode === 'dark' ? 'dark' : 'light',
                preset: typeof parsed.preset === 'string' ? parsed.preset : 'amber',
                accent: normalizeHex(parsed.accent)
            };
        } catch (e) {
            return null;
        }
    }

    function getInitialPrefs() {
        const root = document.documentElement;
        const hasServer = root.getAttribute('data-has-server-theme') === 'true';
        if (hasServer) {
            return {
                mode: root.getAttribute('data-theme') === 'dark' ? 'dark' : 'light',
                preset: root.getAttribute('data-preset') || 'amber',
                accent: normalizeHex(root.getAttribute('data-accent') || DEFAULTS.accent)
            };
        }
        return readStoredPrefs() || { ...DEFAULTS };
    }

    let currentPrefs = getInitialPrefs();
    let saveDebounceTimer = null;

    function applyTheme(prefs, options) {
        const opts = options || {};
        const mode = prefs.mode === 'dark' ? 'dark' : 'light';
        const accent = normalizeHex(prefs.accent || (PRESETS[prefs.preset] && PRESETS[prefs.preset].hex) || DEFAULTS.accent);
        const preset = prefs.preset || 'custom';

        currentPrefs = { mode, preset, accent };

        const root = document.documentElement;
        const rgb = hexToRgb(accent);
        const darkShade = mixHex(accent, '#000000', 0.16);
        const lightTint = mode === 'dark' ? mixHex(accent, '#0f172a', 0.75) : mixHex(accent, '#ffffff', 0.86);
        const contrast = getContrastColor(accent);

        root.setAttribute('data-theme', mode);
        root.setAttribute('data-preset', preset);
        root.setAttribute('data-accent', accent);

        root.style.setProperty('--primary-color', accent);
        root.style.setProperty('--primary-color-dark', darkShade);
        root.style.setProperty('--primary-color-rgb', `${rgb.r}, ${rgb.g}, ${rgb.b}`);
        root.style.setProperty('--primary-sidebar-header', lightTint);
        root.style.setProperty('--primary-soft', `rgba(${rgb.r}, ${rgb.g}, ${rgb.b}, ${mode === 'dark' ? 0.18 : 0.12})`);
        root.style.setProperty('--primary-soft-hover', `rgba(${rgb.r}, ${rgb.g}, ${rgb.b}, ${mode === 'dark' ? 0.28 : 0.18})`);
        root.style.setProperty('--primary-border', `rgba(${rgb.r}, ${rgb.g}, ${rgb.b}, ${mode === 'dark' ? 0.40 : 0.30})`);
        root.style.setProperty('--primary-contrast', contrast);
        root.style.setProperty('--primary-glow', `0 8px 20px -6px rgba(${rgb.r}, ${rgb.g}, ${rgb.b}, 0.45)`);

        if (opts.persist !== false) {
            try {
                const json = JSON.stringify(currentPrefs);
                window.localStorage.setItem(getStorageKey(), json);
                window.localStorage.setItem('cml_theme_prefs_last', json);
            } catch (e) { }

            if (opts.syncServer !== false) {
                scheduleServerSave(currentPrefs);
            }
        }

        syncThemePanelUi();
    }

    function scheduleServerSave(prefs) {
        const isAuth = document.documentElement.getAttribute('data-authenticated') === 'true';
        if (!isAuth) return;

        clearTimeout(saveDebounceTimer);
        saveDebounceTimer = setTimeout(function () {
            const tokenEl = document.querySelector('input[name="__RequestVerificationToken"]');
            if (!tokenEl || !tokenEl.value) return;

            fetch('/Profile/SaveThemePreference', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': tokenEl.value
                },
                body: JSON.stringify({
                    mode: prefs.mode,
                    preset: prefs.preset,
                    accent: prefs.accent
                })
            }).catch(function () { /* ignore background sync error */ });
        }, 350);
    }

    function syncThemePanelUi() {
        const modeLightBtn = document.getElementById('themeModeLightBtn');
        const modeDarkBtn = document.getElementById('themeModeDarkBtn');
        if (modeLightBtn && modeDarkBtn) {
            modeLightBtn.classList.toggle('active', currentPrefs.mode === 'light');
            modeDarkBtn.classList.toggle('active', currentPrefs.mode === 'dark');
        }

        const headerIcon = document.getElementById('headerThemeModeIcon');
        if (headerIcon) {
            headerIcon.className = currentPrefs.mode === 'dark' ? 'fa-duotone fa-moon-stars' : 'fa-duotone fa-sun-bright';
        }

        document.querySelectorAll('.theme-swatch-btn').forEach(function (btn) {
            const btnPreset = btn.getAttribute('data-preset');
            const btnColor = normalizeHex(btn.getAttribute('data-color'));
            const isActive = (currentPrefs.preset === btnPreset) || (currentPrefs.accent === btnColor && currentPrefs.preset !== 'custom');
            btn.classList.toggle('active', isActive);
        });

        const colorPicker = document.getElementById('customAccentColorInput');
        const hexPreview = document.getElementById('customAccentHexLabel');
        if (colorPicker) {
            colorPicker.value = currentPrefs.accent;
        }
        if (hexPreview) {
            hexPreview.textContent = currentPrefs.accent.toUpperCase();
        }
    }

    function bindUi() {
        const lightBtn = document.getElementById('themeModeLightBtn');
        const darkBtn = document.getElementById('themeModeDarkBtn');
        const resetBtn = document.getElementById('themeResetBtn');
        const customInput = document.getElementById('customAccentColorInput');
        const quickModeToggle = document.getElementById('quickThemeModeToggle');

        if (lightBtn) {
            lightBtn.addEventListener('click', function () {
                applyTheme({ ...currentPrefs, mode: 'light' });
            });
        }

        if (darkBtn) {
            darkBtn.addEventListener('click', function () {
                applyTheme({ ...currentPrefs, mode: 'dark' });
            });
        }

        if (quickModeToggle) {
            quickModeToggle.addEventListener('click', function () {
                applyTheme({ ...currentPrefs, mode: currentPrefs.mode === 'dark' ? 'light' : 'dark' });
            });
        }

        document.querySelectorAll('.theme-swatch-btn').forEach(function (btn) {
            btn.addEventListener('click', function () {
                const preset = btn.getAttribute('data-preset') || 'custom';
                const color = btn.getAttribute('data-color') || DEFAULTS.accent;
                applyTheme({ ...currentPrefs, preset: preset, accent: color });
            });
        });

        if (customInput) {
            customInput.addEventListener('input', function () {
                applyTheme({ ...currentPrefs, preset: 'custom', accent: customInput.value }, { syncServer: false });
            });
            customInput.addEventListener('change', function () {
                applyTheme({ ...currentPrefs, preset: 'custom', accent: customInput.value });
            });
        }

        if (resetBtn) {
            resetBtn.addEventListener('click', function () {
                applyTheme({ ...DEFAULTS });
            });
        }

        // Prevent theme dropdown from closing when clicking inside controls
        const panel = document.getElementById('themeCustomizerMenu');
        if (panel) {
            panel.addEventListener('click', function (e) {
                e.stopPropagation();
            });
        }

        syncThemePanelUi();
    }

    // Apply immediately on script load
    applyTheme(currentPrefs, { persist: true, syncServer: false });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', bindUi);
    } else {
        bindUi();
    }

    window.CmlTheme = {
        presets: PRESETS,
        apply: applyTheme,
        getCurrent: function () { return { ...currentPrefs }; }
    };
})(window, document);
