(() => {
    "use strict";

    const prefersReducedMotion = () =>
        window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    /**
     * 1. Focus server-rendered validation error summary on page load
     *    so keyboard and screen-reader users hear errors immediately.
     */
    const initErrorSummaryFocus = () => {
        const summary = document.querySelector("[data-error-summary]");
        if (!summary) {
            return;
        }
        const hasVisibleErrors =
            summary.classList.contains("validation-summary-errors") ||
            summary.dataset.errorSummary === "visible";

        if (hasVisibleErrors) {
            summary.focus({ preventScroll: prefersReducedMotion() });
        }
    };

    /**
     * 2. Password visibility toggle buttons (accessible, never blocks paste/password managers).
     */
    const initPasswordToggles = () => {
        document.querySelectorAll("[data-password-toggle]").forEach((button) => {
            button.addEventListener("click", () => {
                const targetId = button.getAttribute("data-password-toggle");
                const input = targetId ? document.getElementById(targetId) : null;
                if (!input) {
                    return;
                }

                const showing = input.type === "text";
                input.type = showing ? "password" : "text";
                button.setAttribute("aria-pressed", String(!showing));
                button.setAttribute(
                    "aria-label",
                    showing ? "Hiện mật khẩu" : "Ẩn mật khẩu"
                );

                const eyeOpen = button.querySelector("[data-icon-show]");
                const eyeClosed = button.querySelector("[data-icon-hide]");
                if (eyeOpen && eyeClosed) {
                    eyeOpen.classList.toggle("d-none", !showing);
                    eyeClosed.classList.toggle("d-none", showing);
                }
            });
        });
    };

    /**
     * 3. Submit button loading state (prevents duplicate submits, respects reduced-motion).
     */
    const initFormSubmitLoading = () => {
        const resetFormState = (form) => {
            const btn = form.querySelector("[data-loading-submit]");
            if (!btn) {
                return;
            }
            btn.disabled = false;
            btn.removeAttribute("aria-busy");
            const idleLabel = btn.querySelector("[data-submit-idle]");
            const busyLabel = btn.querySelector("[data-submit-busy]");
            if (idleLabel && busyLabel) {
                idleLabel.classList.remove("d-none");
                busyLabel.classList.add("d-none");
            }
        };

        document.querySelectorAll("form[data-loading-form]").forEach((form) => {
            form.addEventListener("submit", (event) => {
                if (typeof form.checkValidity === "function" && !form.checkValidity()) {
                    return;
                }

                const btn = form.querySelector("[data-loading-submit]");
                if (!btn || btn.disabled) {
                    if (btn && btn.disabled) {
                        event.preventDefault();
                    }
                    return;
                }

                btn.disabled = true;
                btn.setAttribute("aria-busy", "true");
                const idleLabel = btn.querySelector("[data-submit-idle]");
                const busyLabel = btn.querySelector("[data-submit-busy]");
                if (idleLabel && busyLabel) {
                    idleLabel.classList.add("d-none");
                    busyLabel.classList.remove("d-none");
                }
            });
        });

        window.addEventListener("pageshow", () => {
            document.querySelectorAll("form[data-loading-form]").forEach(resetFormState);
        });
    };

    /**
     * 4. Pure-JS password strength meter on Register page.
     *    Checks length (6-64 chars), UTF-8 byte budget (<= 72 bytes), and character variety.
     */
    const initPasswordStrengthMeter = () => {
        const input = document.querySelector("[data-password-strength-input]");
        const meter = document.querySelector("[data-password-strength-meter]");
        if (!input || !meter) {
            return;
        }

        const labelEl = meter.querySelector("[data-strength-label]");
        const detailEl = meter.querySelector("[data-strength-detail]");
        const encoder = typeof TextEncoder !== "undefined" ? new TextEncoder() : null;

        const evaluate = (value) => {
            const length = value.length;
            const utf8Bytes = encoder ? encoder.encode(value).length : length;

            if (length === 0) {
                return {
                    level: 0,
                    label: "Chưa nhập",
                    detail: "Tối thiểu 6 ký tự (tối đa 64 ký tự / 72 byte UTF-8)"
                };
            }

            if (utf8Bytes > 72 || length > 64) {
                return {
                    level: 1,
                    label: "Quá dài",
                    detail: `${length} ký tự (${utf8Bytes}/72 byte UTF-8 — vượt giới hạn)`
                };
            }

            let score = 0;
            if (length >= 6) score += 1;
            if (length >= 10) score += 1;
            if (/[a-z]/.test(value) && /[A-Z]/.test(value)) score += 1;
            if (/\d/.test(value)) score += 1;
            if (/[^a-zA-Z0-9]/.test(value)) score += 1;

            if (length < 6) {
                return {
                    level: 1,
                    label: "Yếu (cần tối thiểu 6 ký tự)",
                    detail: `${length}/64 ký tự`
                };
            }

            if (score <= 2) {
                return {
                    level: 1,
                    label: "Yếu",
                    detail: `${length}/64 ký tự — thêm chữ hoa, số hoặc ký tự đặc biệt`
                };
            }

            if (score === 3) {
                return {
                    level: 2,
                    label: "Trung bình",
                    detail: `${length}/64 ký tự — nên dài ≥ 10 ký tự để an toàn hơn`
                };
            }

            if (score === 4) {
                return {
                    level: 3,
                    label: "Khá mạnh",
                    detail: `${length}/64 ký tự — đạt chuẩn tốt`
                };
            }

            return {
                level: 4,
                label: "Mạnh",
                detail: `${length}/64 ký tự — bảo mật cao`
            };
        };

        const update = () => {
            const result = evaluate(input.value || "");
            meter.setAttribute("data-level", String(result.level));
            if (labelEl) {
                labelEl.textContent = result.label;
            }
            if (detailEl) {
                detailEl.textContent = result.detail;
            }
        };

        input.addEventListener("input", update);
        update();
    };

    /**
     * 5. Scroll-Triggered Storytelling enhancements for Home page.
     *    Respects prefers-reduced-motion: chapters stay immediately visible when reduced motion is active.
     */
    const initStorytelling = () => {
        const progressBar = document.querySelector("[data-story-progress]");
        const chapters = document.querySelectorAll("[data-story-chapter]");

        if (progressBar) {
            let ticking = false;
            const updateProgress = () => {
                ticking = false;
                const doc = document.documentElement;
                const maxScroll = doc.scrollHeight - window.innerHeight;
                const pct = maxScroll > 0 ? Math.min(100, Math.max(0, (window.scrollY / maxScroll) * 100)) : 0;
                progressBar.style.width = `${pct.toFixed(1)}%`;
            };

            window.addEventListener(
                "scroll",
                () => {
                    if (!ticking) {
                        ticking = true;
                        window.requestAnimationFrame(updateProgress);
                    }
                },
                { passive: true }
            );
            updateProgress();
        }

        if (chapters.length === 0 || prefersReducedMotion() || typeof IntersectionObserver === "undefined") {
            return;
        }

        document.documentElement.classList.add("js-motion-ready");

        const observer = new IntersectionObserver(
            (entries) => {
                entries.forEach((entry) => {
                    if (entry.isIntersecting) {
                        entry.target.classList.add("is-visible");
                        observer.unobserve(entry.target);
                    }
                });
            },
            { threshold: 0.12 }
        );

        chapters.forEach((chapter) => observer.observe(chapter));
    };

    document.addEventListener("DOMContentLoaded", () => {
        initErrorSummaryFocus();
        initPasswordToggles();
        initFormSubmitLoading();
        initPasswordStrengthMeter();
        initStorytelling();
    });
})();
