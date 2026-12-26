// SOCdesk Client-Side Dynamics & Micro-Interactions
document.addEventListener("DOMContentLoaded", function () {
    // 1. Live Synchronized UTC Clock
    function updateUtcClock() {
        const clockEl = document.getElementById("socUtcClockDisplay");
        if (clockEl) {
            const now = new Date();
            const year = now.getUTCFullYear();
            const month = String(now.getUTCMonth() + 1).padStart(2, '0');
            const day = String(now.getUTCDate()).padStart(2, '0');
            const hours = String(now.getUTCHours()).padStart(2, '0');
            const minutes = String(now.getUTCMinutes()).padStart(2, '0');
            const seconds = String(now.getUTCSeconds()).padStart(2, '0');
            clockEl.textContent = `${year}-${month}-${day} ${hours}:${minutes}:${seconds} UTC`;
        }
    }
    updateUtcClock();
    setInterval(updateUtcClock, 1000);

    // 2. Sidebar Mobile Toggle
    const sidebarToggle = document.getElementById("sidebarToggle");
    const sidebar = document.getElementById("appSidebar");
    if (sidebarToggle && sidebar) {
        sidebarToggle.addEventListener("click", function (e) {
            e.preventDefault();
            sidebar.classList.toggle("show");
        });
    }

    // 3. Auto-dismiss Alert Toasts
    const alerts = document.querySelectorAll('.alert-dismissible');
    alerts.forEach(function (alert) {
        setTimeout(function () {
            try {
                const bsAlert = new bootstrap.Alert(alert);
                bsAlert.close();
            } catch (e) { }
        }, 5500);
    });

    // 3b. Global Branded Confirmation Pop-Up Modal (replaces native browser confirm())
    const confirmModalEl = document.getElementById('socConfirmModal');
    if (confirmModalEl) {
        const bsConfirmModal = new bootstrap.Modal(confirmModalEl);
        const titleEl = document.getElementById('socConfirmTitle');
        const msgEl = document.getElementById('socConfirmMessage');
        const iconRingEl = document.getElementById('socConfirmIconRing');
        const iconEl = document.getElementById('socConfirmIcon');
        const acceptBtn = document.getElementById('socConfirmAcceptBtn');
        let pendingForm = null;

        document.addEventListener('submit', function (e) {
            const form = e.target;
            if (!(form instanceof HTMLFormElement)) return;
            const message = form.getAttribute('data-confirm');
            if (!message || form.dataset.confirmed === 'true') return;

            e.preventDefault();
            pendingForm = form;

            const title = form.getAttribute('data-confirm-title') || 'Confirm Action';
            const btnLabel = form.getAttribute('data-confirm-btn') || 'Confirm';
            const tone = form.getAttribute('data-confirm-type') || 'primary';
            const iconClass = form.getAttribute('data-confirm-icon') || 'bi-question-circle-fill';

            titleEl.textContent = title;
            msgEl.textContent = message;

            iconRingEl.className = `soc-confirm-icon-ring tone-${tone}`;
            iconEl.className = `bi ${iconClass}`;

            const btnMap = {
                success: 'btn btn-success rounded-pill px-4 fw-semibold shadow-sm',
                warning: 'btn btn-warning text-dark rounded-pill px-4 fw-semibold shadow-sm',
                danger: 'btn btn-danger rounded-pill px-4 fw-semibold shadow-sm',
                primary: 'btn btn-primary rounded-pill px-4 fw-semibold shadow-sm'
            };
            acceptBtn.className = btnMap[tone] || btnMap.primary;
            acceptBtn.textContent = btnLabel;

            bsConfirmModal.show();
        });

        acceptBtn.addEventListener('click', function () {
            if (pendingForm) {
                const formToSubmit = pendingForm;
                pendingForm = null;
                formToSubmit.dataset.confirmed = 'true';
                bsConfirmModal.hide();
                formToSubmit.submit();
            }
        });

        confirmModalEl.addEventListener('hidden.bs.modal', function () {
            pendingForm = null;
        });
    }

    // 4. Initialize Tooltips
    const tooltipTriggerList = [].slice.call(document.querySelectorAll('[data-bs-toggle="tooltip"]'));
    tooltipTriggerList.map(function (tooltipTriggerEl) {
        return new bootstrap.Tooltip(tooltipTriggerEl);
    });

    // 5. One-Click Copy to Clipboard for Forensics Chips
    document.querySelectorAll('.copy-trigger').forEach(function (btn) {
        btn.addEventListener('click', function (e) {
            e.preventDefault();
            const textToCopy = this.getAttribute('data-copy');
            if (textToCopy) {
                navigator.clipboard.writeText(textToCopy).then(() => {
                    const originalHtml = this.innerHTML;
                    this.innerHTML = '<i class="bi bi-check text-success"></i>';
                    setTimeout(() => {
                        this.innerHTML = originalHtml;
                    }, 1800);
                });
            }
        });
    });
});
