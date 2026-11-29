(() => {
    "use strict";

    const prefersReducedMotion = () =>
        window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    /**
     * 1. Password visibility toggle buttons (accessible, never blocks paste/password managers).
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

    /**
     * 6. Focusable error summary after failed server-side validation.
     */
    const initErrorSummaryFocus = () => {
        const errorSummary = document.querySelector("[data-focus-on-error]");
        if (errorSummary && typeof errorSummary.focus === "function") {
            errorSummary.focus();
        }
    };

    /**
     * 7. Live character counter for review textarea.
     */
    const initCharCounters = () => {
        document.querySelectorAll("[data-char-count-input]").forEach((input) => {
            const key = input.getAttribute("data-char-count-input");
            const counter = key ? document.querySelector(`[data-char-count-for="${key}"]`) : null;
            if (!counter) {
                return;
            }

            const maxLength = Number(input.getAttribute("maxlength")) || 2000;
            const update = () => {
                counter.textContent = `${(input.value || "").length} / ${maxLength} ký tự`;
            };

            input.addEventListener("input", update);
            update();
        });
    };

    /**
     * 8. Client-side preview for review image upload (UX feedback only; server enforces 4-layer check).
     */
    const initReviewImagePreview = () => {
        const input = document.querySelector("[data-image-preview-input]");
        const container = document.querySelector("[data-image-preview]");
        if (!input || !container) {
            return;
        }

        const previewImg = container.querySelector("[data-image-preview-img]");
        const previewName = container.querySelector("[data-image-preview-name]");
        const clearBtn = container.querySelector("[data-image-preview-clear]");
        const errorEl = document.querySelector("[data-image-preview-error]");

        const maxBytes = 5 * 1024 * 1024;
        const allowedMimeTypes = new Set(["image/jpeg", "image/png", "image/webp"]);
        let activeObjectUrl = null;

        const revokePreviewUrl = () => {
            if (activeObjectUrl) {
                URL.revokeObjectURL(activeObjectUrl);
                activeObjectUrl = null;
            }
        };

        const resetPreview = () => {
            revokePreviewUrl();
            if (previewImg) {
                previewImg.removeAttribute("src");
            }
            if (previewName) {
                previewName.textContent = "";
            }
            container.classList.add("d-none");
        };

        const showError = (message) => {
            if (!errorEl) {
                return;
            }
            if (message) {
                errorEl.textContent = message;
                errorEl.classList.remove("d-none");
            } else {
                errorEl.textContent = "";
                errorEl.classList.add("d-none");
            }
        };

        input.addEventListener("change", () => {
            showError("");
            const file = input.files && input.files[0];
            if (!file) {
                resetPreview();
                return;
            }

            if (file.size > maxBytes) {
                resetPreview();
                input.value = "";
                showError("Dung lượng ảnh vượt quá 5 MB. Vui lòng chọn tệp nhỏ hơn.");
                return;
            }

            if (file.type && !allowedMimeTypes.has(file.type.toLowerCase())) {
                resetPreview();
                input.value = "";
                showError("Chỉ hỗ trợ ảnh định dạng JPG, JPEG, PNG hoặc WebP.");
                return;
            }

            revokePreviewUrl();
            activeObjectUrl = URL.createObjectURL(file);
            if (previewImg) {
                previewImg.src = activeObjectUrl;
            }
            if (previewName) {
                const sizeKb = Math.max(1, Math.round(file.size / 1024));
                previewName.textContent = `${file.name} (${sizeKb} KB)`;
            }
            container.classList.remove("d-none");
        });

        if (clearBtn) {
            clearBtn.addEventListener("click", () => {
                input.value = "";
                showError("");
                resetPreview();
                input.focus();
            });
        }

        window.addEventListener("pagehide", revokePreviewUrl);
    };

    document.addEventListener("DOMContentLoaded", () => {
        initPasswordToggles();
        initFormSubmitLoading();
        initPasswordStrengthMeter();
        initStorytelling();
        initErrorSummaryFocus();
        initCharCounters();
        initReviewImagePreview();
    });
})();
