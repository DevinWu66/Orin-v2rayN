namespace v2rayN.Common;

/// <summary>
/// Small, additive WebView2 enhancement for ip.net.coffee pages: a native-looking refresh button
/// placed immediately to the left of the site's own theme palette button.
/// </summary>
internal static class IpPageEnhancer
{
    public const string DocumentScript = """
(function () {
  'use strict';
  var host = (location.hostname || '').toLowerCase();
  if (host !== 'ip.net.coffee' && !host.endsWith('.ip.net.coffee')) return;

  var STYLE_ID = 'orin-page-refresh-style';
  var BUTTON_ID = 'orin-page-refresh';

  var css = `
    #orin-page-refresh {
      position: absolute;
      top: 0;
      right: 36px;
      width: 28px;
      height: 28px;
      margin: 0;
      padding: 0;
      border: 1px solid var(--border-strong, #444c56);
      border-radius: 50%;
      background: var(--bg-card, #161b22);
      color: var(--text, #e6edf3);
      display: flex;
      align-items: center;
      justify-content: center;
      cursor: pointer;
      box-sizing: border-box;
      z-index: 101;
      transition: background 0.15s, transform 0.15s;
      -webkit-tap-highlight-color: transparent;
    }
    #orin-page-refresh:hover { background: var(--bg-hover, #21262d); }
    #orin-page-refresh:active { transform: scale(0.96); }
    #orin-page-refresh:focus-visible { outline: 2px solid var(--text, currentColor); outline-offset: 2px; }
    #orin-page-refresh svg {
      display: block;
      width: 14px;
      height: 14px;
      flex: none;
      stroke: currentColor;
      transform-origin: 50% 50%;
    }
    #orin-page-refresh.is-refreshing svg { animation: orin-page-refresh-spin 0.65s linear infinite; }
    @keyframes orin-page-refresh-spin { to { transform: rotate(360deg); } }
    @media (max-width: 580px) {
      #orin-page-refresh { right: 32px; width: 24px; height: 24px; }
      #orin-page-refresh svg { width: 13px; height: 13px; }
    }
    @media (prefers-reduced-motion: reduce) {
      #orin-page-refresh { transition: none; }
      #orin-page-refresh.is-refreshing svg { animation: none; }
    }
  `;

  function install() {
    if (document.getElementById(BUTTON_ID)) return;
    var paletteWrap = document.getElementById('ts-wrap');
    if (!paletteWrap) return;

    if (!document.getElementById(STYLE_ID)) {
      var style = document.createElement('style');
      style.id = STYLE_ID;
      style.textContent = css;
      (document.head || document.documentElement).appendChild(style);
    }

    var button = document.createElement('button');
    button.id = BUTTON_ID;
    button.type = 'button';
    button.title = '刷新页面';
    button.setAttribute('aria-label', '刷新页面');
    button.innerHTML = '<svg viewBox="0 0 24 24" fill="none" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><path d="M21 2v6h-6"></path><path d="M3 12a9 9 0 0 1 15-6.7L21 8"></path><path d="M3 22v-6h6"></path><path d="M21 12a9 9 0 0 1-15 6.7L3 16"></path></svg>';
    button.addEventListener('click', function (event) {
      event.preventDefault();
      event.stopPropagation();
      if (button.classList.contains('is-refreshing')) return;
      button.classList.add('is-refreshing');
      button.setAttribute('aria-label', '正在刷新页面');
      window.setTimeout(function () { window.location.reload(); }, 120);
    });
    paletteWrap.appendChild(button);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', install, { once: true });
  } else {
    install();
  }
})();
""";
}
