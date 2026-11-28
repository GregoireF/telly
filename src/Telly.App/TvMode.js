// Telly "TV mode": injected into every page and frame shown by Telly.
// 1. Declines cookie consent (privacy-friendly choice).
// 2. Makes the live player fill the window and starts it with sound.
(() => {
  if (window.__tellyTvMode) return;
  window.__tellyTvMode = true;

  const REFUSE = [/^continuer sans accepter/i, /^je refuse/i, /^tout refuser/i, /^refuser/i,
                  /^refuser et fermer/i, /^non merci/i, /^reject all/i, /^decline/i];
  const PLAY = [/^lecture$/i, /^play$/i, /^regarder/i, /^lancer/i];

  const visible = el => { const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0; };
  const label = el => (el.innerText || el.getAttribute('aria-label') || el.title || '').trim();

  function clickMatching(patterns, root = document) {
    for (const el of root.querySelectorAll('button, a[role="button"], [role="button"], a')) {
      const t = label(el);
      if (t && t.length < 60 && visible(el) && patterns.some(p => p.test(t))) { el.click(); return true; }
    }
    return false;
  }

  const css = document.createElement('style');
  css.textContent = `
    .telly-full { position: fixed !important; inset: 0 !important; width: 100vw !important; height: 100vh !important;
      max-width: none !important; max-height: none !important; margin: 0 !important; z-index: 2147483646 !important;
      background: #000 !important; object-fit: contain !important; border: 0 !important; transform: none !important; }
    html.telly-on, html.telly-on body { overflow: hidden !important; background: #000 !important; }`;

  function biggest(nodes) {
    let best = null, area = 0;
    for (const n of nodes) {
      const r = n.getBoundingClientRect(), a = r.width * r.height;
      if (a > area && a > 40000) { best = n; area = a; }
    }
    return best;
  }

  function tick() {
    if (!css.isConnected && document.head) document.head.appendChild(css);
    clickMatching(REFUSE);

    const video = biggest(document.querySelectorAll('video'));
    if (video) {
      video.classList.add('telly-full');
      document.documentElement.classList.add('telly-on');
      if (video.muted) video.muted = false;
      if (video.paused) video.play().catch(() => clickMatching(PLAY));
      return;
    }
    // No video in this document: the player is probably in an iframe (e.g. Dailymotion on a news site).
    const frame = biggest([...document.querySelectorAll('iframe')].filter(f =>
      /dailymotion|player|embed|video|live|direct/i.test(f.src || f.id || f.className)));
    if (frame) {
      frame.classList.add('telly-full');
      frame.setAttribute('allow', 'autoplay; fullscreen');
      document.documentElement.classList.add('telly-on');
    } else {
      clickMatching(PLAY);
    }
  }

  setInterval(tick, 1000);
})();
