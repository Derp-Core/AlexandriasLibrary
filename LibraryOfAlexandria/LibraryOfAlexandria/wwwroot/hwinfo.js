// #region Hardware info
window.hwInfo = {
    get: function () {
        let gpu = "Unknown";
        try {
            const canvas = document.createElement("canvas");
            const gl = canvas.getContext("webgl") || canvas.getContext("experimental-webgl");
            const ext = gl && gl.getExtension("WEBGL_debug_renderer_info");
            if (ext) gpu = gl.getParameter(ext.UNMASKED_RENDERER_WEBGL);
        } catch { }

        return {
            cores: navigator.hardwareConcurrency || 0,
            deviceMemory: navigator.deviceMemory || 0,
            gpu: gpu
        };
    }
};
// #endregion

// #region Library shuffle
// The whole animation runs here in the browser, so it doesn't wait on the server between steps.
// Only the cards that are on screen are animated, so big libraries stay smooth.
window.libShuffle = (function () {
    const FLIP_MS = 600;        // keep equal to the .flip-inner transition in app.css
    const STAGGER_MS = 20;      // delay between one card's flip and the next
    const STAGGER_CAP = 30;     // after this many cards the rest flip together
    const SCATTER_MS = 550;     // one round of cards swapping places
    const MAX_DELAY = FLIP_MS + STAGGER_CAP * STAGGER_MS + 50;

    const wait = ms => new Promise(resolve => setTimeout(resolve, ms));

    // The direct children of the grid, in page order
    function cards(selector) {
        const grid = document.querySelector(selector);
        return grid ? Array.from(grid.children) : [];
    }

    // True if the card is on screen (with a small margin), so it is worth animating
    function onScreen(el) {
        const r = el.getBoundingClientRect();
        return r.bottom > -80 && r.top < window.innerHeight + 80;
    }

    // Flips one card face down (true) or face up (false)
    function setFlip(el, flipped, delayMs, animate) {
        const inner = el.querySelector(".flip-inner");
        if (!inner) return;
        inner.style.transitionDelay = animate ? delayMs + "ms" : "0ms";
        inner.style.transitionDuration = animate ? "" : "0ms";
        // The faces swap visibility halfway through the turn. These tell the CSS when that is.
        inner.style.setProperty("--flip-delay", animate ? delayMs + "ms" : "0ms");
        inner.style.setProperty("--flip-half", animate ? (FLIP_MS / 2) + "ms" : "0ms");
        inner.classList.toggle("flipped", flipped);
    }

    // Removes the timing styles the animation added
    function clearFlipTiming(selector) {
        cards(selector).forEach(el => {
            const inner = el.querySelector(".flip-inner");
            if (inner) {
                inner.style.transitionDelay = "";
                inner.style.transitionDuration = "";
                inner.style.removeProperty("--flip-delay");
                inner.style.removeProperty("--flip-half");
            }
        });
    }

    // Removes the movement styles the animation added to one card
    function clearMove(el) {
        el.style.transition = "";
        el.style.transform = "";
        el.style.zIndex = "";
        el.style.willChange = "";
        delete el.dataset.px;
        delete el.dataset.py;
        delete el.dataset.rot;
    }

    // A random ordering of 0..n-1
    function shuffled(n) {
        const a = Array.from({ length: n }, (_, i) => i);
        for (let i = n - 1; i > 0; i--) {
            const j = Math.floor(Math.random() * (i + 1));
            [a[i], a[j]] = [a[j], a[i]];
        }
        return a;
    }

    return {
        // Step 1: scroll the grid into view and flip every card to the Steam logo
        flipDown: async function (selector) {
            const grid = document.querySelector(selector);
            if (!grid) return;
            grid.scrollIntoView({ behavior: "smooth", block: "start" });
            await wait(450);

            let n = 0;
            cards(selector).forEach(el => {
                const visible = onScreen(el);
                setFlip(el, true, visible ? Math.min(n++, STAGGER_CAP) * STAGGER_MS : 0, visible);
            });
            await wait(MAX_DELAY);
        },

        // Step 2: the visible cards swap places around the grid, a few rounds in a row
        scatter: async function (selector, rounds) {
            const moving = cards(selector).filter(onScreen);
            if (moving.length < 2) return;

            // Where each slot sits in the grid, ignoring any transforms
            const pos = moving.map(el => ({ x: el.offsetLeft, y: el.offsetTop }));
            moving.forEach(el => {
                el.style.willChange = "transform";
                el.style.transition = "transform " + SCATTER_MS + "ms ease-in-out";
            });

            for (let round = 0; round < rounds; round++) {
                const perm = shuffled(moving.length);
                moving.forEach((el, k) => {
                    const target = pos[perm[k]];
                    const rot = (Math.random() * 28 - 14).toFixed(1);
                    el.dataset.px = target.x;      // remembered so the next step can start from here
                    el.dataset.py = target.y;
                    el.dataset.rot = rot;
                    el.style.zIndex = 1 + Math.floor(Math.random() * 50);
                    el.style.transform =
                        "translate(" + (target.x - pos[k].x) + "px, " + (target.y - pos[k].y) + "px) rotate(" + rot + "deg)";
                });
                await wait(SCATTER_MS + 40);
            }
        },

        // Step 3: the page has been re-sorted. Cards that were scattered glide from where they
        // were to their new places. Measuring and jumping back happens before the next paint,
        // so the cards don't visibly jump.
        glide: async function (selector, ms) {
            const moved = cards(selector).filter(el => el.dataset.px !== undefined);
            if (moved.length === 0) return;

            // Clear the transforms to find where each card now belongs
            moved.forEach(el => {
                el.style.transition = "none";
                el.style.transform = "";
            });
            const info = moved.map(el => ({ el: el, x: el.offsetLeft, y: el.offsetTop }));

            // Put each card back where it visually was, without animating
            info.forEach(i => {
                const dx = parseFloat(i.el.dataset.px) - i.x;
                const dy = parseFloat(i.el.dataset.py) - i.y;
                i.el.style.transform = "translate(" + dx + "px, " + dy + "px) rotate(" + i.el.dataset.rot + "deg)";
            });
            void document.body.offsetHeight;

            // Then glide to the new place
            info.forEach(i => {
                i.el.style.transition = "transform " + ms + "ms cubic-bezier(0.22, 0.8, 0.3, 1)";
                i.el.style.transform = "";
            });
            await wait(ms + 80);
            moved.forEach(clearMove);
        },

        // Step 4: flip every card face up, first place first
        flipUp: async function (selector) {
            let n = 0;
            cards(selector).forEach(el => {
                const visible = onScreen(el);
                setFlip(el, false, visible ? Math.min(n++, STAGGER_CAP) * STAGGER_MS : 0, visible);
            });
            await wait(MAX_DELAY);
            clearFlipTiming(selector);
        },

        // Puts everything back to normal. Used if the animation fails halfway.
        reset: function (selector) {
            cards(selector).forEach(el => {
                clearMove(el);
                const inner = el.querySelector(".flip-inner");
                if (inner) inner.classList.remove("flipped");
            });
            clearFlipTiming(selector);
        }
    };
})();
// #endregion