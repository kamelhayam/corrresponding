(() => {
    const rootEl = document.getElementById('correspondenceDetailsConfig') || document.body;

    const messagesByLang = {
        ar: {
            readyToSign: 'المستند جاهز للتوقيع بالقلم الإلكتروني قبل التحويل.',
            noImageSelected: 'يرجى اختيار مرفق صورة أولاً.',
            noSignatureDrawn: 'يرجى رسم التوقيع أولاً قبل المعاينة أو الحفظ.',
            savingSignedDoc: 'جاري حفظ المستند الموقّع...',
            savedSuccess: 'تم حفظ المستند الموقّع بنجاح وإضافته إلى المرفقات.',
            saveFailed: 'تعذر حفظ المستند الموقّع. حاولي مرة أخرى.',
            previewNoSignature: 'لم يتم رسم توقيع بعد؛ سيتم عرض المستند الحالي في المعاينة.',
            previewUpdated: 'تم تحديث معاينة المستند مع التوقيع بنجاح.',
            drawOnDocFirst: 'يرجى رسم التوقيع على المستند أولاً.',
            docNotLoaded: 'المستند لم يُحمّل بعد؛ انتظر قليلاً أو أعد تحميله.',
            networkError: 'حدث خطأ أثناء الاتصال بالخادم.'
        },
        en: {
            readyToSign: 'The document is ready for e-pen signing before routing.',
            noImageSelected: 'Please select an image attachment first.',
            noSignatureDrawn: 'Please draw your signature first before previewing or saving.',
            savingSignedDoc: 'Saving signed document...',
            savedSuccess: 'Signed document saved and added to attachments successfully.',
            saveFailed: 'Failed to save the signed document. Please try again.',
            previewNoSignature: 'No signature drawn yet; the current document will be shown in the preview.',
            previewUpdated: 'Document preview with signature updated successfully.',
            drawOnDocFirst: 'Please draw your signature on the document first.',
            docNotLoaded: 'Document is not loaded yet; please wait or reload it.',
            networkError: 'A network error occurred while contacting the server.'
        },
        fr: {
            readyToSign: 'Le document est prêt pour la signature électronique avant acheminement.',
            noImageSelected: 'Veuillez d\'abord sélectionner une pièce jointe image.',
            noSignatureDrawn: 'Veuillez dessiner votre signature avant l\'aperçu ou l\'enregistrement.',
            savingSignedDoc: 'Enregistrement du document signé...',
            savedSuccess: 'Document signé enregistré et ajouté aux pièces jointes avec succès.',
            saveFailed: 'Impossible d\'enregistrer le document signé. Veuillez réessayer.',
            previewNoSignature: 'Aucune signature tracée ; le document actuel sera affiché dans l\'aperçu.',
            previewUpdated: 'Aperçu du document avec signature mis à jour avec succès.',
            drawOnDocFirst: 'Veuillez d\'abord dessiner votre signature sur le document.',
            docNotLoaded: 'Le document n\'est pas encore chargé ; veuillez patienter ou recharger.',
            networkError: 'Une erreur réseau s\'est produite lors de la connexion au serveur.'
        }
    };
    const config = Object.assign({
        templateName: rootEl?.dataset.templateName || '',
        originDepartmentId: rootEl?.dataset.originDepartmentId || '',
        originDepartmentName: rootEl?.dataset.originDepartmentName || '',
        departmentId: rootEl?.dataset.departmentId || '',
        departmentName: rootEl?.dataset.departmentName || '',
        employeeCode: rootEl?.dataset.employeeCode || '',
        employeeName: rootEl?.dataset.employeeName || '',
        topText: rootEl?.dataset.topText || '',
        stampText: rootEl?.dataset.stampText || '',
        stampColor: rootEl?.dataset.stampColor || '#155b4b',
        subject: rootEl?.dataset.subject || '',
        body: rootEl?.dataset.body || '',
        summary: rootEl?.dataset.summary || '',
        logoUrl: rootEl?.dataset.logoUrl || '/images/arado-logo.png',
        correspondenceId: rootEl?.dataset.correspondenceId || '',
        referenceNumber: rootEl?.dataset.referenceNumber || '',
        verifyToken: rootEl?.dataset.verifyToken || '',
        attachmentsSummary: rootEl?.dataset.attachmentsSummary || 'بدون',
        direction: rootEl?.dataset.direction || '',
        createdAt: rootEl?.dataset.createdAt || '',
        canViewContent: rootEl?.dataset.canViewContent === 'true',
        isReadOnlyCc: rootEl?.dataset.readonlyCc === 'true',
        lang: (rootEl?.dataset.lang || 'ar').toLowerCase(),
        getSignaturesUrl: rootEl?.dataset.getSignaturesUrl || '/Correspondence/GetMySignatures',
        saveSignatureUrl: rootEl?.dataset.saveSignatureUrl || '/Correspondence/SaveSignature',
        saveSignedDocUrl: rootEl?.dataset.saveSignedDocUrl || '/Correspondence/SaveSignedDocument'
    }, window.config || {});



    const i18n = messagesByLang[config.lang] || messagesByLang.ar;
    function initRouteActionValidation() {
        const routeForm = document.getElementById('routeActionForm');
        if (!routeForm) return;

        const deptEl = document.getElementById('routeToDeptSelect');
        const empEl = document.getElementById('routeToEmpSelect');
        const msgEl = document.getElementById('routeTargetValidationMsg');
        const isRtl = (document.documentElement.dir || 'rtl').toLowerCase() === 'rtl';

        function getFieldValue(el) {
            if (!el) return '';
            if (el.tomselect) {
                const val = el.tomselect.getValue();
                return Array.isArray(val) ? (val[0] || '').toString().trim() : (val || '').toString().trim();
            }
            return (el.value || '').toString().trim();
        }

        function clearValidationError() {
            if (!msgEl) return;
            msgEl.classList.add('d-none');
            msgEl.textContent = '';
        }

        function handleFieldChange() {
            if (getFieldValue(deptEl) || getFieldValue(empEl)) {
                clearValidationError();
            }
        }

        deptEl?.addEventListener('change', handleFieldChange);
        empEl?.addEventListener('change', handleFieldChange);
        deptEl?.tomselect?.on('change', handleFieldChange);
        empEl?.tomselect?.on('change', handleFieldChange);

        routeForm.addEventListener('submit', (e) => {
            const hasDept = Boolean(getFieldValue(deptEl));
            const hasEmp = Boolean(getFieldValue(empEl));

            if (!hasDept && !hasEmp) {
                e.preventDefault();
                if (msgEl) {
                    msgEl.textContent = isRtl
                        ? 'يجب اختيار القسم المحال إليه أو الموظف المحال إليه قبل تنفيذ الإحالة.'
                        : 'Please select a target department or employee before submitting routing.';
                    msgEl.classList.remove('d-none');
                }
                (deptEl?.tomselect?.control || deptEl)?.focus();
                return;
            }

            clearValidationError();
        });
    }
    function getAntiForgeryToken() {
        return document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
    }


    let selectedSavedSignatureUrl = '';

    function drawDataUrlOnSignaturePad(canvas, src) {
        if (!canvas || !src) return;
        const ctx = canvas.getContext('2d');
        if (!ctx) return;

        const img = new Image();
        img.onload = () => {
            const rect = canvas.getBoundingClientRect();
            const wBox = rect.width || canvas.width;
            const hBox = rect.height || canvas.height;
            ctx.save();
            ctx.setTransform(1, 0, 0, 1, 0, 0);
            const ratio = Math.max(window.devicePixelRatio || 1, 1);
            ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
            ctx.clearRect(0, 0, wBox, hBox);
            const scale = Math.min(wBox / (img.naturalWidth || 1), hBox / (img.naturalHeight || 1));
            const dw = (img.naturalWidth || 1) * scale;
            const dh = (img.naturalHeight || 1) * scale;
            ctx.drawImage(img, (wBox - dw) / 2, (hBox - dh) / 2, dw, dh);
            ctx.restore();
        };
        img.src = src;
    }

    async function loadSavedSignaturesIntoSelect(selectedId = '') {
        const sel = document.getElementById('savedSignaturesSelect');
        const canvas = document.getElementById('signatureCanvas');
        const hiddenInput = document.getElementById('signatureDataUrl');
        if (!sel || !config.getSignaturesUrl) return;

        try {
            const res = await fetch(config.getSignaturesUrl, {
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!res.ok) return;

            const items = await res.json().catch(() => []);
            const placeholder = config.lang === 'en' ? '-- Saved signatures --' : '-- اختر توقيعاً محفوظاً --';
            sel.innerHTML = `<option value="">${placeholder}</option>`;

            let chosenUrl = '';
            for (const item of items) {
                const url = item.previewUrl || item.dataUrl || item.url || '';
                if (!url) continue;
                const opt = document.createElement('option');
                opt.value = url;
                opt.dataset.sigId = String(item.id ?? '');
                opt.textContent = item.originalFileName || item.label || `Signature #${item.id}`;
                if (selectedId && String(item.id) === String(selectedId)) {
                    opt.selected = true;
                    chosenUrl = url;
                }
                sel.appendChild(opt);
            }

            if (!chosenUrl && items.length > 0) {
                const firstUrl = items[0].previewUrl || items[0].dataUrl || items[0].url || '';
                if (firstUrl) {
                    sel.selectedIndex = 1;
                    chosenUrl = firstUrl;
                }
            }

            if (chosenUrl) {
                selectedSavedSignatureUrl = chosenUrl;
                if (hiddenInput) hiddenInput.value = chosenUrl;
                drawDataUrlOnSignaturePad(canvas, chosenUrl);
            }
        } catch {
            // تجاهل بهدوء إذا لم يتوفر المسار
        }
    }
    // ==========================================
    // 1) لوحة التوقيع الإلكتروني المستقلة
    // ==========================================
    function initStandaloneSignaturePad() {
        const canvas = document.getElementById('signatureCanvas');
        const btnClear = document.getElementById('btnClearSignature');
        const btnSave = document.getElementById('btnSaveSignature');
        const hiddenInput = document.getElementById('signatureDataUrl');
        const approveForm = document.getElementById('approveDispatchForm');
        const statusEl = document.getElementById('signatureStatus');

        if (!canvas) return;
        const ctx = canvas.getContext('2d');
        if (!ctx) return;

        let isDrawing = false;
        let hasInk = false;

        function resizeCanvas() {
            const rect = canvas.getBoundingClientRect();
            if (!rect.width || !rect.height) return;
            const ratio = Math.max(window.devicePixelRatio || 1, 1);
            canvas.width = Math.round(rect.width * ratio);
            canvas.height = Math.round(rect.height * ratio);
            ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
            ctx.lineCap = 'round';
            ctx.lineJoin = 'round';
            ctx.strokeStyle = '#0c1f3a';
            ctx.lineWidth = 2.2;
        }

        resizeCanvas();
        window.addEventListener('resize', resizeCanvas);

        function getPos(e) {
            const rect = canvas.getBoundingClientRect();
            return {
                x: e.clientX - rect.left,
                y: e.clientY - rect.top
            };
        }

        const savedSelect = document.getElementById('savedSignaturesSelect');
        savedSelect?.addEventListener('change', (e) => {
            const url = (e.target.value || '').trim();
            selectedSavedSignatureUrl = url;
            if (hiddenInput) hiddenInput.value = url;
            if (url) {
                hasInk = true;
                drawDataUrlOnSignaturePad(canvas, url);
            }
        });

        canvas.addEventListener('pointerdown', (e) => {
            if (e.pointerType === 'mouse' && e.button !== 0) return;
            e.preventDefault();
            isDrawing = true;
            hasInk = true;
            const pos = getPos(e);
            ctx.beginPath();
            ctx.moveTo(pos.x, pos.y);
            try { canvas.setPointerCapture(e.pointerId); } catch { }
        });

        canvas.addEventListener('pointermove', (e) => {
            if (!isDrawing) return;
            e.preventDefault();
            const pos = getPos(e);
            ctx.lineWidth = e.pressure && e.pressure > 0 ? Math.max(1.2, e.pressure * 3.8) : 2.2;
            ctx.lineTo(pos.x, pos.y);
            ctx.stroke();
        });

        function stopDrawing() {
            if (!isDrawing) return;
            isDrawing = false;
            ctx.closePath();
            if (hasInk && hiddenInput) {
                hiddenInput.value = canvas.toDataURL('image/png');
            }
        }

        canvas.addEventListener('pointerup', stopDrawing);
        canvas.addEventListener('pointercancel', stopDrawing);

        btnClear?.addEventListener('click', () => {
            const rect = canvas.getBoundingClientRect();
            selectedSavedSignatureUrl = '';
            if (savedSelect) savedSelect.value = '';

            ctx.clearRect(0, 0, rect.width, rect.height);
            hasInk = false;
            if (hiddenInput) hiddenInput.value = '';
            if (statusEl) {
                statusEl.className = 'small text-muted';
                statusEl.textContent = '';
            }
        });

        approveForm?.addEventListener('submit', () => {
            if (hasInk && hiddenInput) {
                hiddenInput.value = canvas.toDataURL('image/png');
            }
        });

        btnSave?.addEventListener('click', async () => {
            if (!hasInk) {
                if (statusEl) {
                    statusEl.className = 'small text-danger';
                    statusEl.textContent = i18n.noSignatureDrawn;
                }
                return;
            }

            const dataUrl = canvas.toDataURL('image/png');
            if (hiddenInput) hiddenInput.value = dataUrl;

            const token = getAntiForgeryToken();
            const body = new URLSearchParams({
                correspondenceId: config.correspondenceId,
                signatureDataUrl: dataUrl,
                __RequestVerificationToken: token
            });

            btnSave.disabled = true;
            try {
                const res = await fetch(config.saveSignatureUrl, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/x-www-form-urlencoded',
                        'RequestVerificationToken': token
                    },
                    body: body.toString()
                });

                const result = await res.json().catch(() => ({}));
                if (res.ok) {
                    if (statusEl) {
                        statusEl.className = 'small text-success fw-semibold';
                        statusEl.textContent = result.message || i18n.savedSuccess;
                    }
                    setTimeout(() => location.reload(), 800);
                } else if (statusEl) {
                    statusEl.className = 'small text-danger';
                    statusEl.textContent = result.message || i18n.saveFailed;
                }
            } catch {
                if (statusEl) {
                    statusEl.className = 'small text-danger';
                    statusEl.textContent = i18n.networkError;
                }
            } finally {
                btnSave.disabled = false;
            }
        });
    }

    // ==========================================
    // 2) التوقيع المباشر على المستند + المعاينة
    // ==========================================
    function initDocSignModuleaaaaaaaaaaaaa() {
        const docSelect = document.getElementById('docToSignSelect');
        const docCanvas = document.getElementById('docSignCanvas');
        const btnResetDoc = document.getElementById('btnReloadDocImage');
        const btnPreviewSignedDoc = document.getElementById('btnPreviewSignedDoc');
        const btnSaveSignedDoc = document.getElementById('btnApplySigToDoc');
        const docStatus = document.getElementById('docSignStatus');
        const signedPreviewBox = document.getElementById('signedDocPreviewBox');
        const signedPreviewImg = document.getElementById('signedDocPreviewImg');

        const opt = docSelect.options[docSelect.selectedIndex];
        const isTemplate = opt?.dataset?.isTemplate === 'true' || docSelect.value === 'template';

        if (isTemplate) {
            isTemplateMode = true;
            loadedImageObj = null;
            drawTemplateSheetOnCanvas(docCanvas, config);
            dCtx.lineCap = 'round';
            dCtx.lineJoin = 'round';
            dCtx.strokeStyle = '#0c1f3a';
            dCtx.fillStyle = '#0c1f3a';
            signedOnDoc = false;
            setDocStatus(i18n.readyToSign);
            return;
        }

        isTemplateMode = false;

        if (!docSelect || !docCanvas) return;
        const dCtx = docCanvas.getContext('2d');
        if (!dCtx) return;

        let drawingDoc = false;
        let signedOnDoc = false;
        let loadedImageObj = null;

        function setDocStatus(message, cssClass = 'small text-muted') {
            if (docStatus) {
                docStatus.className = cssClass;
                docStatus.textContent = message;
            }
        }

        function drawLoadedImage() {
            if (!loadedImageObj) return;

            const parentWidth = docCanvas.parentElement?.clientWidth || 0;
            const containerWidth = parentWidth > 40 ? parentWidth - 20 : 340;
            const targetWidth = Math.max(160, Math.round(containerWidth));

            const imgW = loadedImageObj.naturalWidth || loadedImageObj.width || 800;
            const imgH = loadedImageObj.naturalHeight || loadedImageObj.height || 1000;
            const scale = targetWidth / imgW;
            const targetHeight = Math.max(160, Math.round(imgH * scale));

            docCanvas.width = targetWidth;
            docCanvas.height = targetHeight;

            dCtx.setTransform(1, 0, 0, 1, 0, 0);
            dCtx.clearRect(0, 0, docCanvas.width, docCanvas.height);
            dCtx.drawImage(loadedImageObj, 0, 0, docCanvas.width, docCanvas.height);
            dCtx.lineCap = 'round';
            dCtx.lineJoin = 'round';
            dCtx.strokeStyle = '#0c1f3a';
            dCtx.fillStyle = '#0c1f3a';

            // مزامنة حالة الـ overlay مع أبعاد الصورة الجديدة
            docSignState.canvas = docCanvas;
            docSignState.sigImg = null;
            docSignState.locked = true;
            captureDocBaseSnapshot();

            signedOnDoc = false;
            setDocStatus(i18n.readyToSign);
        }









        function loadSelectedDocument() {
            const opt = docSelect.options[docSelect.selectedIndex];
            const isTemplate = opt?.dataset?.isTemplate === 'true' || docSelect.value === 'template';

            if (isTemplate) {
                isTemplateMode = true;
                loadedImageObj = null;
                const templateCfg = Object.assign({}, config, { body: stripHtml(config.body) });
                drawTemplateSheetOnCanvas(docCanvas, templateCfg);
                dCtx.setTransform(1, 0, 0, 1, 0, 0);
                dCtx.lineCap = 'round';
                dCtx.lineJoin = 'round';
                dCtx.strokeStyle = '#0c1f3a';
                dCtx.fillStyle = '#0c1f3a';

                docSignState.canvas = docCanvas;
                docSignState.sigImg = null;
                docSignState.locked = true;
                captureDocBaseSnapshot();

                signedOnDoc = false;
                setDocStatus(i18n.readyToSign);
                return;
            }

            isTemplateMode = false;
            const url = opt?.getAttribute('data-preview-url');
            if (!url) {
                setDocStatus(i18n.noImageSelected, 'small text-danger');
                return;
            }

            const img = new Image();
            // أضيفي crossOrigin فقط للروابط الخارجية حتى لا تفشل الصور المحلية/المحمية بالكوكيز
            try {
                const parsed = new URL(url, window.location.origin);
                if (parsed.origin !== window.location.origin) {
                    img.crossOrigin = 'anonymous';
                }
            } catch {
                // تجاهل في حال كان المسار نسبيًا
            }

            img.onload = () => {
                loadedImageObj = img;
                drawLoadedImage();
            };
            img.onerror = () => {
                setDocStatus(i18n.noImageSelected, 'small text-danger');
            };
            img.src = url;
        }
        function getDocPosFromClient(clientX, clientY) {
            const rect = docCanvas.getBoundingClientRect();
            if (!rect.width || !rect.height) return { x: 0, y: 0 };
            return {
                x: ((clientX - rect.left) / rect.width) * docCanvas.width,
                y: ((clientY - rect.top) / rect.height) * docCanvas.height
            };
        }

        function beginDocDraw(clientX, clientY, pressure = 0.5) {
            if (typeof docSignState !== 'undefined' && docSignState.sigImg && !docSignState.locked) {
                const pos = getDocPosFromClient(clientX, clientY);
                const drawW = docSignState.w * docSignState.scale;
                const drawH = docSignState.h * docSignState.scale;
                const insideOverlay =
                    pos.x >= docSignState.x && pos.x <= docSignState.x + drawW &&
                    pos.y >= docSignState.y && pos.y <= docSignState.y + drawH;

                if (insideOverlay) {
                    return;
                }
            }

            drawingDoc = true;
            signedOnDoc = true;
            const pos = getDocPosFromClient(clientX, clientY);
            const width = pressure > 0 ? Math.max(2, pressure * 4) : 3;
            dCtx.lineWidth = width;
            dCtx.fillStyle = '#0c1f3a';
            dCtx.strokeStyle = '#0c1f3a';
            dCtx.beginPath();
            dCtx.arc(pos.x, pos.y, width / 2, 0, Math.PI * 2);
            dCtx.fill();
            dCtx.beginPath();
            dCtx.moveTo(pos.x, pos.y);
        }
        function moveDocDraw(clientX, clientY, pressure = 0.5) {
            if (!drawingDoc) return;
            signedOnDoc = true;
            const pos = getDocPosFromClient(clientX, clientY);
            dCtx.lineWidth = pressure > 0 ? Math.max(2, pressure * 4) : 3;
            dCtx.lineTo(pos.x, pos.y);
            dCtx.stroke();
        }

        function endDocDraw() {
            if (!drawingDoc) return;
            drawingDoc = false;
            dCtx.closePath();
        }


        docCanvas.addEventListener('pointerdown', (e) => {
            if (e.pointerType === 'mouse' && e.button !== 0) return;

            if (typeof docSignState !== 'undefined' && docSignState.sigImg && !docSignState.locked) {
                const { px, py } = getCanvasCoords(e, docCanvas);
                const drawW = docSignState.w * docSignState.scale;
                const drawH = docSignState.h * docSignState.scale;
                const insideOverlay =
                    px >= docSignState.x && px <= docSignState.x + drawW &&
                    py >= docSignState.y && py <= docSignState.y + drawH;

                if (insideOverlay) {
                    e.preventDefault();
                    return; // اترك السحب لـ initSignatureDragControls
                }
            }

            e.preventDefault();
            beginDocDraw(e.clientX, e.clientY, e.pressure);
            try { docCanvas.setPointerCapture(e.pointerId); } catch { }
        });

        docCanvas.addEventListener('pointermove', (e) => {
            if (!drawingDoc) return;
            e.preventDefault();
            moveDocDraw(e.clientX, e.clientY, e.pressure);
        });
        docCanvas.addEventListener('pointerup', endDocDraw);
        docCanvas.addEventListener('pointercancel', endDocDraw);

        docSelect.addEventListener('change', loadSelectedDocument);

        btnResetDoc?.addEventListener('click', () => {
            //drawingDoc = false;

            //if (loadedImageObj) {
            //    drawLoadedImage();
            //} else {
            //    loadSelectedDocument();
            //}


            drawingDoc = false;
            if (isTemplateMode) {
                loadSelectedDocument();
            } else if (loadedImageObj) {
                drawLoadedImage();
            } else {
                loadSelectedDocument();
            }
        });

        btnPreviewSignedDoc?.addEventListener('click', () => {
            //if (!docCanvas.width || !docCanvas.height || !loadedImageObj)
                if (!docCanvas.width || !docCanvas.height || (!loadedImageObj && !isTemplateMode))
            {
                setDocStatus(i18n.docNotLoaded, 'small text-danger');
                return;
            }

            const previewDataUrl = docCanvas.toDataURL('image/png');
            if (signedPreviewImg && signedPreviewBox) {
                signedPreviewImg.src = previewDataUrl;
                signedPreviewBox.classList.remove('d-none');
                signedPreviewBox.style.display = 'block';
                signedPreviewImg.style.display = 'block';
                signedPreviewBox.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
            }

            if (!signedOnDoc) {
                setDocStatus(i18n.previewNoSignature, 'small text-warning');
            } else {
                setDocStatus(i18n.previewUpdated, 'small text-success fw-semibold');
            }
        });

        btnSaveSignedDoc?.addEventListener('click', async () => {
            if (!signedOnDoc) {
                setDocStatus(i18n.drawOnDocFirst, 'small text-danger');
                return;
            }

            const dataUrl = docCanvas.toDataURL('image/png');
            if (signedPreviewImg && signedPreviewBox) {
                signedPreviewImg.src = dataUrl;
                signedPreviewBox.classList.remove('d-none');
                signedPreviewBox.style.display = 'block';
            }

            const token = getAntiForgeryToken();
            const body = new URLSearchParams({
                correspondenceId: config.correspondenceId,
                sourceAttachmentId: docSelect.value,
                signedDocumentDataUrl: dataUrl,
                __RequestVerificationToken: token
            });

            btnSaveSignedDoc.disabled = true;
            setDocStatus(i18n.savingSignedDoc);
            try {
                const res = await fetch(config.saveSignedDocUrl, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/x-www-form-urlencoded',
                        'RequestVerificationToken': token
                    },
                    body: body.toString()
                });

                const data = await res.json().catch(() => ({}));
                if (res.ok) {
                    setDocStatus(data.message || i18n.savedSuccess, 'small text-success fw-semibold');
                    setTimeout(() => location.reload(), 900);
                } else {
                    setDocStatus(data.message || i18n.saveFailed, 'small text-danger');
                }
            } catch {
                setDocStatus(i18n.networkError, 'small text-danger');
            } finally {
                btnSaveSignedDoc.disabled = false;
            }
        });

        loadSelectedDocument();
    }

    function updateOfficialSignedPreviewخمي(previewUrl, fileName, version) {
        const previewEl = document.getElementById('aradoOfficialPreview');
        if (!previewEl || !previewUrl) return;

        let wrapper = document.getElementById('officialSignedDocWrapper');
        let img = document.getElementById('officialSignedDocImg');
        let meta = document.getElementById('officialSignedDocMeta');

        if (!wrapper) {
            wrapper = document.createElement('div');
            wrapper.id = 'officialSignedDocWrapper';
            wrapper.className = 'mt-3 pt-3 border-top';
            wrapper.innerHTML = `
                <div class="small fw-bold mb-2">
                    المستند الموقّع المعتمد
                    <span class="text-muted fw-normal" id="officialSignedDocMeta"></span>
                </div>
                <img id="officialSignedDocImg"
                     alt=""
                     class="img-fluid border rounded bg-white"
                     style="max-height:320px; object-fit:contain;" />
            `;
            previewEl.appendChild(wrapper);
            img = document.getElementById('officialSignedDocImg');
            meta = document.getElementById('officialSignedDocMeta');
        }

        const sep = previewUrl.includes('?') ? '&' : '?';
        const bustedUrl = `${previewUrl}${sep}v=${Date.now()}`;

        if (img) {
            img.src = bustedUrl;
            img.alt = fileName || 'Signed Document';
            img.style.maxHeight = '320px';
            img.classList.remove('d-none');
        }
        if (meta) {
            meta.textContent = version
                ? `(v${version} · ${fileName || ''})`
                : (fileName ? `(${fileName})` : '');
        }
        wrapper.classList.remove('d-none');

        const signedBox = document.getElementById('signedDocPreviewBox');
        const signedPreviewImg = document.getElementById('signedDocPreviewImg');
        if (signedPreviewImg) signedPreviewImg.src = bustedUrl;
        if (signedBox) signedBox.classList.remove('d-none');
    }

    function updateOfficialSignedPreview(previewUrl, fileName, version) {
        const previewEl = document.getElementById('aradoOfficialPreview');
        if (!previewEl || !previewUrl) return;

        let wrapper = document.getElementById('officialSignedDocWrapper');
        let list = document.getElementById('officialSignedDocsList');
        let meta = document.getElementById('officialSignedDocMeta');

        if (!wrapper) {
            wrapper = document.createElement('div');
            wrapper.id = 'officialSignedDocWrapper';
            wrapper.className = 'mt-3 pt-3 border-top';
            wrapper.innerHTML = `
                <div class="small fw-bold mb-2">
                    المستندات الموقّعة المعتمدة
                    <span class="text-muted fw-normal" id="officialSignedDocMeta"></span>
                </div>
                <div class="d-flex flex-column gap-3" id="officialSignedDocsList"></div>
            `;
            previewEl.appendChild(wrapper);
            list = document.getElementById('officialSignedDocsList');
            meta = document.getElementById('officialSignedDocMeta');
        }

        const sep = previewUrl.includes('?') ? '&' : '?';
        const bustedUrl = `${previewUrl}${sep}v=${Date.now()}`;

        if (list) {
            // إزالة أي img فارغ مبدئي مخفي
            const emptyPlaceholder = list.querySelector('img[src=""]');
            if (emptyPlaceholder) emptyPlaceholder.remove();

            // إزالة id="officialSignedDocImg" من العناصر السابقة
            list.querySelectorAll('#officialSignedDocImg').forEach(el => el.removeAttribute('id'));

            const card = document.createElement('div');
            card.className = 'border rounded p-2 bg-white';
            card.innerHTML = `
                <div class="small text-muted mb-1">${version ? `v${version} · ` : ''}${fileName || 'Signed Document'}</div>
                <img id="officialSignedDocImg"
                     data-role="signed-doc"
                     src="${bustedUrl}"
                     alt="${fileName || 'Signed Document'}"
                     class="img-fluid border rounded bg-white d-block"
                     style="max-height:320px; object-fit:contain;" />
            `;
            list.prepend(card);
        }

        if (meta) {
            meta.textContent = version
                ? `(v${version} · ${fileName || ''})`
                : (fileName ? `(${fileName})` : '');
        }
        wrapper.classList.remove('d-none');

        const signedBox = document.getElementById('signedDocPreviewBox');
        const signedPreviewImg = document.getElementById('signedDocPreviewImg');
        if (signedPreviewImg) signedPreviewImg.src = bustedUrl;
        if (signedBox) signedBox.classList.remove('d-none');
    }

    function initDocSignModule() {
        const docSelect = document.getElementById('docToSignSelect');
        const docCanvas = document.getElementById('docSignCanvas');
        const btnResetDoc = document.getElementById('btnReloadDocImage');
        const btnPreviewSignedDoc = document.getElementById('btnPreviewSignedDoc');
        const btnSaveSignedDoc = document.getElementById('btnApplySigToDoc');
        const docStatus = document.getElementById('docSignStatus');
        const signedPreviewBox = document.getElementById('signedDocPreviewBox');
        const signedPreviewImg = document.getElementById('signedDocPreviewImg');

        if (!docSelect || !docCanvas) return;
        const dCtx = docCanvas.getContext('2d');
        if (!dCtx) return;

        function syncBaseSnapshot() {
            if (!docCanvas || docCanvas.width < 50 || docCanvas.height < 50) return;
            if (typeof docSignState === 'undefined') return;
            docSignState.canvas = docCanvas;
            docSignState.baseCanvas.width = docCanvas.width;
            docSignState.baseCanvas.height = docCanvas.height;
            const bCtx = docSignState.baseCanvas.getContext('2d');
            if (!bCtx) return;
            bCtx.setTransform(1, 0, 0, 1, 0, 0);
            bCtx.clearRect(0, 0, docSignState.baseCanvas.width, docSignState.baseCanvas.height);
            bCtx.drawImage(docCanvas, 0, 0);
        }

        function resetOverlayState() {
            if (typeof docSignState === 'undefined') return;
            docSignState.canvas = docCanvas;
            docSignState.sigImg = null;
            docSignState.locked = true;
            docSignState.dragging = false;
        }

        function bakeOverlayIfAny() {
            if (typeof docSignState === 'undefined' || !docSignState.sigImg) return false;
            docSignState.canvas = docCanvas;
            docSignState.locked = true;
            renderDocWithOverlay();
            syncBaseSnapshot();
            docSignState.sigImg = null;
            signedOnDoc = true;
            return true;
        }

        let drawingDoc = false;
        let signedOnDoc = false;
        let loadedImageObj = null;
        let isTemplateMode = false;

        function setDocStatus(message, cssClass = 'small text-muted') {
            if (docStatus) {
                docStatus.className = cssClass;
                docStatus.textContent = message;
            }
        }

        function stripHtml(html) {
            const div = document.createElement('div');
            div.innerHTML = html || '';
            return (div.textContent || div.innerText || '').trim();
        }

        function drawLoadedImage() {
            if (!loadedImageObj) return;

            const parentWidth = docCanvas.parentElement?.clientWidth || 0;
            const containerWidth = parentWidth > 40 ? parentWidth - 20 : 340;
            const targetWidth = Math.max(160, Math.round(containerWidth));

            const imgW = loadedImageObj.naturalWidth || loadedImageObj.width || 800;
            const imgH = loadedImageObj.naturalHeight || loadedImageObj.height || 1000;
            const scale = targetWidth / imgW;
            const targetHeight = Math.max(160, Math.round(imgH * scale));

            docCanvas.width = targetWidth;
            docCanvas.height = targetHeight;
            const ink = getSignatureInkColor();
            dCtx.setTransform(1, 0, 0, 1, 0, 0);
            dCtx.clearRect(0, 0, docCanvas.width, docCanvas.height);
            dCtx.drawImage(loadedImageObj, 0, 0, docCanvas.width, docCanvas.height);
            dCtx.lineCap = 'round';
            dCtx.lineJoin = 'round';
            //dCtx.strokeStyle = '#0c1f3a';
            //dCtx.fillStyle = '#0c1f3a';
            dCtx.strokeStyle = ink;
            dCtx.fillStyle = ink;

            resetOverlayState();
            syncBaseSnapshot();

            signedOnDoc = false;
            setDocStatus(i18n.readyToSign);
        }

        function loadSelectedDocument() {
            const opt = docSelect.options[docSelect.selectedIndex];
            const isTemplate = opt?.dataset?.isTemplate === 'true' || docSelect.value === 'template';

            if (isTemplate) {
                isTemplateMode = true;
                loadedImageObj = null;
                const templateCfg = Object.assign({}, config, {
                    body: stripHtml(config.body),
                    onLogoLoaded: () => {
                        if (!isTemplateMode || docSignState?.sigImg) return;
                        dCtx.setTransform(1, 0, 0, 1, 0, 0);
                        syncBaseSnapshot();
                    }
                });
                const ink = getSignatureInkColor();
              
                drawTemplateSheetOnCanvas(docCanvas, templateCfg);
                dCtx.setTransform(1, 0, 0, 1, 0, 0);
                dCtx.lineCap = 'round';
                dCtx.lineJoin = 'round';
                //dCtx.strokeStyle = '#0c1f3a';
                //dCtx.fillStyle = '#0c1f3a';
                dCtx.fillStyle = ink;
                dCtx.strokeStyle = ink;

                resetOverlayState();
                syncBaseSnapshot();

                signedOnDoc = false;
                setDocStatus(i18n.readyToSign);
                return;
            }

            isTemplateMode = false;
            const url = opt?.getAttribute('data-preview-url');
            if (!url) {
                setDocStatus(i18n.noImageSelected, 'small text-danger');
                return;
            }

            const img = new Image();
            try {
                const parsed = new URL(url, window.location.origin);
                if (parsed.origin !== window.location.origin) {
                    img.crossOrigin = 'anonymous';
                }
            } catch {
                // تجاهل في حال كان المسار نسبيًا
            }

            img.onload = () => {
                loadedImageObj = img;
                drawLoadedImage();
            };
            img.onerror = () => {
                setDocStatus(i18n.noImageSelected, 'small text-danger');
            };
            img.src = url;
        }

        function getDocPosFromClient(clientX, clientY) {
            const rect = docCanvas.getBoundingClientRect();
            if (!rect.width || !rect.height) return { x: 0, y: 0 };
            return {
                x: ((clientX - rect.left) / rect.width) * docCanvas.width,
                y: ((clientY - rect.top) / rect.height) * docCanvas.height
            };
        }

        function beginDocDraw(clientX, clientY, pressure = 0.5) {
            drawingDoc = true;
            signedOnDoc = true;
            const ink = getSignatureInkColor();
          
            const pos = getDocPosFromClient(clientX, clientY);
            const width = pressure > 0 ? Math.max(2, pressure * 4) : 3;
            dCtx.lineWidth = width;
            dCtx.fillStyle = ink;
            dCtx.strokeStyle = ink;
            dCtx.beginPath();
            dCtx.arc(pos.x, pos.y, width / 2, 0, Math.PI * 2);
            dCtx.fill();
            dCtx.beginPath();
            dCtx.moveTo(pos.x, pos.y);
        }

        function moveDocDraw(clientX, clientY, pressure = 0.5) {
            if (!drawingDoc) return;
            signedOnDoc = true;
            const pos = getDocPosFromClient(clientX, clientY);
            dCtx.lineWidth = pressure > 0 ? Math.max(2, pressure * 4) : 3;
            dCtx.lineTo(pos.x, pos.y);
            dCtx.stroke();
        }

        function endDocDraw() {
            if (!drawingDoc) return;
            drawingDoc = false;
            dCtx.closePath();
            syncBaseSnapshot();
        }

        docCanvas.addEventListener('pointerdown', (e) => {
            if (e.pointerType === 'mouse' && e.button !== 0) return;
            e.preventDefault();
            beginDocDraw(e.clientX, e.clientY, e.pressure);
            try { docCanvas.setPointerCapture(e.pointerId); } catch { }
        });

        docCanvas.addEventListener('pointermove', (e) => {
            if (!drawingDoc) return;
            e.preventDefault();
            moveDocDraw(e.clientX, e.clientY, e.pressure);
        });

        docCanvas.addEventListener('pointerup', endDocDraw);
        docCanvas.addEventListener('pointercancel', endDocDraw);

        docSelect.addEventListener('change', loadSelectedDocument);

        btnResetDoc?.addEventListener('click', () => {
            drawingDoc = false;
            if (isTemplateMode) {
                loadSelectedDocument();
            } else if (loadedImageObj) {
                drawLoadedImage();
            } else {
                loadSelectedDocument();
            }
        });

        btnPreviewSignedDoc?.addEventListener('click', () => {
            if (!docCanvas.width || !docCanvas.height || (!loadedImageObj && !isTemplateMode)) {
                setDocStatus(i18n.docNotLoaded, 'small text-danger');
                return;
            }

            bakeOverlayIfAny();
            const previewDataUrl = docCanvas.toDataURL('image/png');
            if (signedPreviewImg && signedPreviewBox) {
                signedPreviewImg.src = previewDataUrl;
                signedPreviewBox.classList.remove('d-none');
                signedPreviewBox.style.display = 'block';
                signedPreviewImg.style.display = 'block';
                signedPreviewBox.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
            }

            if (!signedOnDoc) {
                setDocStatus(i18n.previewNoSignature, 'small text-warning');
            } else {
                setDocStatus(i18n.previewUpdated, 'small text-success fw-semibold');
            }
        });

        btnSaveSignedDoc?.addEventListener('click', async () => {
            if (!signedOnDoc && !docSignState?.sigImg) {
                setDocStatus(i18n.drawOnDocFirst, 'small text-danger');
                return;
            }

            bakeOverlayIfAny();
            const dataUrl = docCanvas.toDataURL('image/png');
            if (signedPreviewImg && signedPreviewBox) {
                signedPreviewImg.src = dataUrl;
                signedPreviewBox.classList.remove('d-none');
                signedPreviewBox.style.display = 'block';
            }

            const sourceAttachmentId = isTemplateMode ? '' : docSelect.value;
            const token = getAntiForgeryToken();
            const body = new URLSearchParams({
                correspondenceId: config.correspondenceId,
                sourceAttachmentId: sourceAttachmentId,
                signedDocumentDataUrl: dataUrl,
                __RequestVerificationToken: token
            });

            btnSaveSignedDoc.disabled = true;
            setDocStatus(i18n.savingSignedDoc);
            try {
                const res = await fetch(config.saveSignedDocUrl, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/x-www-form-urlencoded',
                        'RequestVerificationToken': token
                    },
                    body: body.toString()
                });

                const data = await res.json().catch(() => ({}));
                if (res.ok) {
                    setDocStatus(data.message || i18n.savedSuccess, 'small text-success fw-semibold');
                    if (data.previewUrl) {
                        updateOfficialSignedPreview(data.previewUrl, data.fileName, data.version);
                    } else {
                        setTimeout(() => location.reload(), 900);
                    }
                } else {
                    setDocStatus(data.message || i18n.saveFailed, 'small text-danger');
                }
            } catch {
                setDocStatus(i18n.networkError, 'small text-danger');
            } finally {
                btnSaveSignedDoc.disabled = false;
            }
        });

        loadSelectedDocument();
    }
    // ==========================================
    // 3) رسم وطباعة باركود المعاملة
    // ==========================================
    function initBarcodeModule() {
        const barcodeCanvas = document.getElementById('correspondenceBarcodeCanvas');
        const btnPrintBarcode = document.getElementById('btnPrintBarcode');
        const barcodeValue = config.referenceNumber || `CORR-${config.correspondenceId}`;

        function renderBarcode(canvasEl, text) {
            if (!canvasEl || !text) return;
            const ctx = canvasEl.getContext('2d');
            if (!ctx) return;

            const width = canvasEl.parentElement?.clientWidth
                ? Math.min(320, canvasEl.parentElement.clientWidth - 24)
                : 280;
            const height = 64;
            canvasEl.width = width;
            canvasEl.height = height;

            ctx.fillStyle = '#ffffff';
            ctx.fillRect(0, 0, width, height);

            let seed = 0;
            for (let i = 0; i < text.length; i++) {
                seed = ((seed << 5) - seed) + text.charCodeAt(i);
                seed |= 0;
            }

            const bars = [];
            for (let i = 0; i < 42; i++) {
                seed = (seed * 1664525 + 1013904223) | 0;
                const bit = (seed >>> 30) & 1;
                const barWidth = bit ? 3 : 1.5;
                bars.push({ width: barWidth, dark: i % 2 === 0 });
            }

            const totalUnits = bars.reduce((sum, b) => sum + b.width + 1.5, 0);
            let x = Math.max(8, (width - totalUnits) / 2);

            ctx.fillStyle = '#0f172a';
            bars.forEach(b => {
                if (b.dark) {
                    ctx.fillRect(x, 6, b.width, height - 12);
                }
                x += b.width + 1.5;
            });
        }

        renderBarcode(barcodeCanvas, barcodeValue);

        btnPrintBarcode?.addEventListener('click', () => {
            const area = document.getElementById('printableBarcodeArea');
            const imgData = barcodeCanvas?.toDataURL('image/png') || '';
            const win = window.open('', '_blank', 'width=420,height=300');
            if (!win || !area) return;

            win.document.write(`
                <html dir="${config.lang === 'ar' ? 'rtl' : 'ltr'}">
                <head>
                    <title>${barcodeValue}</title>
                    <style>
                        body { font-family: Arial, sans-serif; text-align: center; padding: 16px; }
                        .label-box { border: 1px dashed #333; padding: 12px; display: inline-block; }
                        .ref { font-weight: bold; font-size: 16px; margin-bottom: 6px; }
                        .meta { font-size: 12px; color: #555; margin-top: 6px; }
                    </style>
                </head>
                <body>
                    <div class="label-box">
                        <div class="ref">${barcodeValue}</div>
                        ${imgData ? `<img src="${imgData}" style="max-width: 260px; height: 60px;" />` : ''}
                        <div class="meta">${config.direction} · ${new Date().toLocaleDateString()}</div>
                    </div>
                    <script>window.onload = () => { window.print(); window.close(); };<\/script>
                </body>
                </html>
            `);
            win.document.close();
        });
    }
    function renderLinearBarcode(canvasEl, text) {
        if (!canvasEl || !text) return;
        const ctx = canvasEl.getContext('2d');
        if (!ctx) return;

        const width = canvasEl.parentElement?.clientWidth
            ? Math.min(300, canvasEl.parentElement.clientWidth - 24)
            : 260;
        const height = 64;
        canvasEl.width = width;
        canvasEl.height = height;

        ctx.fillStyle = '#ffffff';
        ctx.fillRect(0, 0, width, height);

        let seed = 0;
        for (let i = 0; i < text.length; i++) {
            seed = ((seed << 5) - seed) + text.charCodeAt(i);
            seed |= 0;
        }

        const bars = [];
        for (let i = 0; i < 42; i++) {
            seed = (seed * 1664525 + 1013904223) | 0;
            const bit = (seed >>> 30) & 1;
            const barWidth = bit ? 3 : 1.5;
            bars.push({ width: barWidth, dark: i % 2 === 0 });
        }

        const totalUnits = bars.reduce((sum, b) => sum + b.width + 1.5, 0);
        let x = Math.max(8, (width - totalUnits) / 2);

        ctx.fillStyle = '#0f172a';
        bars.forEach(b => {
            if (b.dark) {
                ctx.fillRect(x, 6, b.width, height - 12);
            }
            x += b.width + 1.5;
        });
    }

    function generateReedSolomonEC(data, ecCount) {
        const exp = new Array(256).fill(0);
        const log = new Array(256).fill(0);
        let x = 1;
        for (let i = 0; i < 255; i++) {
            exp[i] = x;
            log[x] = i;
            x <<= 1;
            if (x & 0x100) x ^= 0x11D;
        }

        function gfMul(a, b) {
            if (a === 0 || b === 0) return 0;
            return exp[(log[a] + log[b]) % 255];
        }

        let gen = [1];
        for (let i = 0; i < ecCount; i++) {
            const next = new Array(gen.length + 1).fill(0);
            const root = exp[i];
            for (let j = 0; j < gen.length; j++) {
                next[j] ^= gen[j];
                next[j + 1] ^= gfMul(gen[j], root);
            }
            gen = next;
        }

        const msg = data.concat(new Array(ecCount).fill(0));
        for (let i = 0; i < data.length; i++) {
            const factor = msg[i];
            if (factor === 0) continue;
            for (let j = 0; j < gen.length; j++) {
                msg[i + j] ^= gfMul(gen[j], factor);
            }
        }

        return msg.slice(data.length);
    }

    function buildQrMatrix(text) {
        const size = 25;
        const grid = Array.from({ length: size }, () => Array(size).fill(null));
        const reserved = Array.from({ length: size }, () => Array(size).fill(false));

        function placeFinder(row, col) {
            for (let r = -1; r <= 7; r++) {
                for (let c = -1; c <= 7; c++) {
                    const rr = row + r;
                    const cc = col + c;
                    if (rr < 0 || rr >= size || cc < 0 || cc >= size) continue;
                    const inBox = r >= 0 && r <= 6 && c >= 0 && c <= 6;
                    const isBorder = r === 0 || r === 6 || c === 0 || c === 6;
                    const isCenter = r >= 2 && r <= 4 && c >= 2 && c <= 4;
                    grid[rr][cc] = inBox && (isBorder || isCenter);
                    reserved[rr][cc] = true;
                }
            }
        }

        placeFinder(0, 0);
        placeFinder(0, size - 7);
        placeFinder(size - 7, 0);

        for (let r = -2; r <= 2; r++) {
            for (let c = -2; c <= 2; c++) {
                const rr = 18 + r;
                const cc = 18 + c;
                if (reserved[rr][cc]) continue;
                const isEdge = Math.abs(r) === 2 || Math.abs(c) === 2;
                const isMid = r === 0 && c === 0;
                grid[rr][cc] = isEdge || isMid;
                reserved[rr][cc] = true;
            }
        }

        for (let i = 8; i < size - 8; i++) {
            const val = i % 2 === 0;
            if (!reserved[6][i]) {
                grid[6][i] = val;
                reserved[6][i] = true;
            }
            if (!reserved[i][6]) {
                grid[i][6] = val;
                reserved[i][6] = true;
            }
        }

        grid[size - 8][8] = true;
        reserved[size - 8][8] = true;

        for (let i = 0; i < 9; i++) {
            if (i < size) {
                reserved[8][i] = true;
                reserved[i][8] = true;
            }
        }
        for (let i = 0; i < 8; i++) {
            reserved[8][size - 1 - i] = true;
            reserved[size - 1 - i][8] = true;
        }

        const encoder = new TextEncoder();
        const bytes = Array.from(encoder.encode(text || 'CORR')).slice(0, 32);
        const bits = [];

        function pushBits(value, length) {
            for (let i = length - 1; i >= 0; i--) {
                bits.push(((value >>> i) & 1) === 1);
            }
        }

        pushBits(0b0100, 4);
        pushBits(bytes.length, 8);
        for (const b of bytes) {
            pushBits(b, 8);
        }

        const totalDataBits = 34 * 8;
        const terminatorLen = Math.min(4, totalDataBits - bits.length);
        pushBits(0, terminatorLen);
        while (bits.length % 8 !== 0) {
            bits.push(false);
        }

        const padBytes = [0xEC, 0x11];
        let padIdx = 0;
        while (bits.length < totalDataBits) {
            pushBits(padBytes[padIdx % 2], 8);
            padIdx++;
        }

        const dataCodewords = [];
        for (let i = 0; i < totalDataBits; i += 8) {
            let cw = 0;
            for (let j = 0; j < 8; j++) {
                cw = (cw << 1) | (bits[i + j] ? 1 : 0);
            }
            dataCodewords.push(cw);
        }

        const ecCodewords = generateReedSolomonEC(dataCodewords, 10);
        const allCodewords = dataCodewords.concat(ecCodewords);

        let bitCursor = 0;
        let upward = true;
        for (let col = size - 1; col > 0; col -= 2) {
            if (col === 6) col--;
            const rows = upward
                ? Array.from({ length: size }, (_, idx) => size - 1 - idx)
                : Array.from({ length: size }, (_, idx) => idx);

            for (const row of rows) {
                for (const cOffset of [0, -1]) {
                    const c = col + cOffset;
                    if (c < 0 || reserved[row][c]) continue;
                    const cwIndex = Math.floor(bitCursor / 8);
                    const bitInCw = 7 - (bitCursor % 8);
                    const rawBit = cwIndex < allCodewords.length
                        ? (((allCodewords[cwIndex] >>> bitInCw) & 1) === 1)
                        : false;

                    const masked = (row + c) % 2 === 0 ? !rawBit : rawBit;
                    grid[row][c] = masked;
                    bitCursor++;
                }
            }
            upward = !upward;
        }

        const formatBits = [1, 1, 1, 0, 1, 1, 1, 1, 1, 0, 0, 0, 1, 0, 0].map(v => v === 1);
        const topLeftCoords = [
            [0, 8], [1, 8], [2, 8], [3, 8], [4, 8], [5, 8], [7, 8], [8, 8],
            [8, 7], [8, 5], [8, 4], [8, 3], [8, 2], [8, 1], [8, 0]
        ];
        topLeftCoords.forEach(([r, c], idx) => {
            grid[r][c] = formatBits[idx];
        });

        for (let i = 0; i < 7; i++) {
            grid[size - 1 - i][8] = formatBits[i];
        }
        for (let i = 0; i < 8; i++) {
            grid[8][size - 8 + i] = formatBits[7 + i];
        }

        return grid;
    }

    function renderQr(canvasEl, text) {
        if (!canvasEl || !text) return;
        const ctx = canvasEl.getContext('2d');
        if (!ctx) return;

        const matrix = buildQrMatrix(text);
        const modules = matrix.length;
        const quietZone = 2;
        const size = 150;
        const cellSize = size / (modules + quietZone * 2);

        canvasEl.width = size;
        canvasEl.height = size;

        ctx.fillStyle = '#ffffff';
        ctx.fillRect(0, 0, size, size);

        ctx.fillStyle = '#0f172a';
        for (let r = 0; r < modules; r++) {
            for (let c = 0; c < modules; c++) {
                if (matrix[r][c]) {
                    const x = Math.round((c + quietZone) * cellSize);
                    const y = Math.round((r + quietZone) * cellSize);
                    const w = Math.ceil(cellSize);
                    const h = Math.ceil(cellSize);
                    ctx.fillRect(x, y, w, h);
                }
            }
        }
    }

    function renderLinearBarcode(canvasEl, text) {
        if (!canvasEl || !text) return;
        const ctx = canvasEl.getContext('2d');
        if (!ctx) return;

        const width = canvasEl.parentElement?.clientWidth
            ? Math.min(300, canvasEl.parentElement.clientWidth - 24)
            : 260;
        const height = 64;
        canvasEl.width = width;
        canvasEl.height = height;

        ctx.fillStyle = '#ffffff';
        ctx.fillRect(0, 0, width, height);

        let seed = 0;
        for (let i = 0; i < text.length; i++) {
            seed = ((seed << 5) - seed) + text.charCodeAt(i);
            seed |= 0;
        }

        const bars = [];
        for (let i = 0; i < 42; i++) {
            seed = (seed * 1664525 + 1013904223) | 0;
            const bit = (seed >>> 30) & 1;
            const barWidth = bit ? 3 : 1.5;
            bars.push({ width: barWidth, dark: i % 2 === 0 });
        }

        const totalUnits = bars.reduce((sum, b) => sum + b.width + 1.5, 0);
        let x = Math.max(8, (width - totalUnits) / 2);

        ctx.fillStyle = '#0f172a';
        bars.forEach(b => {
            if (b.dark) {
                ctx.fillRect(x, 6, b.width, height - 12);
            }
            x += b.width + 1.5;
        });
    }

    function initTrackingCodesModuleooooo() {
        const modeSelect = document.getElementById('labelPrintModeSelect');
        const qrWrapper = document.getElementById('qrPrintWrapper');
        const barcodeWrapper = document.getElementById('barcodePrintWrapper');
        const barcodeCanvas = document.getElementById('correspondenceBarcodeCanvas');
        const qrCanvas = document.getElementById('correspondenceQrCanvas');
        const btnPrint = document.getElementById('btnPrintBarcode');
        const refCode = config.referenceNumber || `CORR-${config.correspondenceId}`;
        const detailsUrl = config.correspondenceId
            ? `${window.location.origin}/Correspondence/Details/${config.correspondenceId}`
            : '';
        const qrPayload = detailsUrl && detailsUrl.length <= 34
            ? detailsUrl
            : `ID:${config.correspondenceId}|REF:${refCode}|${config.createdAt}`;

        //const refCode = config.referenceNumber || `CORR-${config.correspondenceId}`;
        //const qrPayload = `ID:${config.correspondenceId}|REF:${refCode}|DIR:${config.direction}`;

        renderLinearBarcode(barcodeCanvas, refCode);
        renderQr(qrCanvas, qrPayload);

        function applyModeVisibility() {
            const mode = modeSelect?.value || 'qr';
            const showQr = mode === 'qr' || mode === 'both';
            const showBarcode = mode === 'barcode' || mode === 'both';

            qrWrapper?.classList.toggle('d-none', !showQr);
            barcodeWrapper?.classList.toggle('d-none', !showBarcode);
        }

        applyModeVisibility();
        modeSelect?.addEventListener('change', applyModeVisibility);

        btnPrint?.addEventListener('click', () => {
            const area = document.getElementById('printableBarcodeArea');
            if (!area) return;

            const mode = modeSelect?.value || 'qr';
            const showQr = mode === 'qr' || mode === 'both';
            const showBarcode = mode === 'barcode' || mode === 'both';

            const qrImg = showQr && qrCanvas ? qrCanvas.toDataURL('image/png') : '';
            const barcodeImg = showBarcode && barcodeCanvas ? barcodeCanvas.toDataURL('image/png') : '';

            const win = window.open('', '_blank', 'width=440,height=420');
            if (!win) return;

            win.document.write(`
                <html dir="${config.lang === 'ar' ? 'rtl' : 'ltr'}">
                <head>
                    <title>${refCode}</title>
                    <style>
                        body { font-family: Arial, sans-serif; text-align: center; padding: 16px; }
                        .label-box { border: 1px dashed #333; padding: 14px; display: inline-block; }
                        .ref { font-weight: bold; font-size: 16px; margin-bottom: 10px; }
                        .codes { display: flex; flex-direction: column; align-items: center; gap: 10px; }
                        .meta { font-size: 12px; color: #555; margin-top: 10px; }
                    </style>
                </head>
                <body>
                    <div class="label-box">
                        <div class="ref">${refCode}</div>
                        <div class="codes">
                            ${qrImg ? `<img src="${qrImg}" style="width: 145px; height: 145px;" />` : ''}
                            ${barcodeImg ? `<img src="${barcodeImg}" style="max-width: 250px; height: 60px;" />` : ''}
                        </div>
                        <div class="meta">${config.direction} · ${new Date().toLocaleDateString()}</div>
                    </div>
                    <script>window.onload = () => { window.print(); window.close(); };<\/script>
                </body>
                </html>
            `);
            win.document.close();
        });
    }


    function initTrackingCodesModuleىث() {
        const modeSelect = document.getElementById('labelPrintModeSelect');
        const qrWrapper = document.getElementById('qrPrintWrapper');
        const barcodeWrapper = document.getElementById('barcodePrintWrapper');
        const barcodeCanvas = document.getElementById('correspondenceBarcodeCanvas');
        const qrCanvas = document.getElementById('correspondenceQrCanvas');
        const btnPrint = document.getElementById('btnPrintBarcode');
        const refCode = config.referenceNumber || `CORR-${config.correspondenceId}`;

        const verifyToken = (rootEl?.dataset.verifyToken || config.verifyToken || '').trim();
        const verifyBase = config.correspondenceId
            ? `${window.location.origin}/Correspondence/Verify/${config.correspondenceId}`
            : '';
        const verifyUrl = verifyBase
            ? (verifyToken ? `${verifyBase}?token=${encodeURIComponent(verifyToken)}` : verifyBase)
            : '';

        // ملاحظة: buildQrMatrix الحالية محدودة بسعة بيانات صغيرة (حوالي 34 بايت).
        // لو الرابط أطول من سعة المصفوفة الحالية، استخدمي مسارًا نسبيًا أو مرّري رابط التحقق عبر مكتبة QR تدعم URLs كاملة.
        const qrPayload = (verifyUrl && verifyUrl.length <= 34)
            ? verifyUrl
            : (verifyBase && verifyBase.length <= 34
                ? verifyBase
                : `ID:${config.correspondenceId}|REF:${refCode}|${config.createdAt}`);

        renderLinearBarcode(barcodeCanvas, refCode);
        renderQr(qrCanvas, qrPayload);

        function applyModeVisibility() {
            const mode = modeSelect?.value || 'qr';
            const showQr = mode === 'qr' || mode === 'both';
            const showBarcode = mode === 'barcode' || mode === 'both';

            qrWrapper?.classList.toggle('d-none', !showQr);
            barcodeWrapper?.classList.toggle('d-none', !showBarcode);
        }

        applyModeVisibility();
        modeSelect?.addEventListener('change', applyModeVisibility);

        btnPrint?.addEventListener('click', () => {
            const area = document.getElementById('printableBarcodeArea');
            if (!area) return;

            const mode = modeSelect?.value || 'qr';
            const showQr = mode === 'qr' || mode === 'both';
            const showBarcode = mode === 'barcode' || mode === 'both';

            const qrImg = showQr && qrCanvas ? qrCanvas.toDataURL('image/png') : '';
            const barcodeImg = showBarcode && barcodeCanvas ? barcodeCanvas.toDataURL('image/png') : '';

            const win = window.open('', '_blank', 'width=440,height=420');
            if (!win) return;

            win.document.write(`
                <html dir="${config.lang === 'ar' ? 'rtl' : 'ltr'}">
                <head>
                    <title>${refCode}</title>
                    <style>
                        body { font-family: Arial, sans-serif; text-align: center; padding: 16px; }
                        .label-box { border: 1px dashed #333; padding: 14px; display: inline-block; }
                        .ref { font-weight: bold; font-size: 16px; margin-bottom: 10px; }
                        .codes { display: flex; flex-direction: column; align-items: center; gap: 10px; }
                        .meta { font-size: 12px; color: #555; margin-top: 10px; }
                    </style>
                </head>
                <body>
                    <div class="label-box">
                        <div class="ref">${refCode}</div>
                        <div class="codes">
                            ${qrImg ? `<img src="${qrImg}" style="width: 145px; height: 145px;" />` : ''}
                            ${barcodeImg ? `<img src="${barcodeImg}" style="max-width: 250px; height: 60px;" />` : ''}
                        </div>
                        <div class="meta">${config.direction} · ${new Date().toLocaleDateString()}</div>
                    </div>
                    <script>window.onload = () => { window.print(); window.close(); };<\/script>
                </body>
                </html>
            `);
            win.document.close();
        });
    }

    function escapeHtml(value) {
        return String(value ?? '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function initTrackingCodesModule() {
        const modeSelect = document.getElementById('labelPrintModeSelect');
        const qrWrapper = document.getElementById('qrPrintWrapper');
        const barcodeWrapper = document.getElementById('barcodePrintWrapper');
        const barcodeCanvas = document.getElementById('correspondenceBarcodeCanvas');
        const qrCanvas = document.getElementById('correspondenceQrCanvas');
        const btnPrint = document.getElementById('btnPrintBarcode');
        const configEl = document.getElementById('correspondenceDetailsConfig');

        const refCode = config.referenceNumber || `CORR-${config.correspondenceId}`;
        const verifyToken = (configEl?.dataset.verifyToken || config.verifyToken || '').trim();
        const verifyBase = config.correspondenceId
            ? `${window.location.origin}/Correspondence/Verify/${config.correspondenceId}`
            : '';
        const verifyUrl = verifyBase
            ? (verifyToken ? `${verifyBase}?token=${encodeURIComponent(verifyToken)}` : verifyBase)
            : '';

        const qrPayload = verifyUrl || verifyBase || `ID:${config.correspondenceId}|REF:${refCode}|${config.createdAt || ''}`;

        renderLinearBarcode(barcodeCanvas, refCode);
        renderQr(qrCanvas, qrPayload);

        function applyModeVisibility() {
            const mode = modeSelect?.value || 'qr';
            const showQr = mode === 'qr' || mode === 'both';
            const showBarcode = mode === 'barcode' || mode === 'both';

            qrWrapper?.classList.toggle('d-none', !showQr);
            barcodeWrapper?.classList.toggle('d-none', !showBarcode);
        }

        applyModeVisibility();
        modeSelect?.addEventListener('change', applyModeVisibility);

        btnPrint?.addEventListener('click', () => {
            const area = document.getElementById('printableBarcodeArea');
            if (!area) return;

            const mode = modeSelect?.value || 'qr';
            const showQr = mode === 'qr' || mode === 'both';
            const showBarcode = mode === 'barcode' || mode === 'both';

            const qrImg = showQr && typeof qrCanvas?.toDataURL === 'function' ? qrCanvas.toDataURL('image/png') : '';
            const barcodeImg = showBarcode && typeof barcodeCanvas?.toDataURL === 'function' ? barcodeCanvas.toDataURL('image/png') : '';

            const win = window.open('', '_blank', 'width=440,height=420');
            if (!win) return;

            const dir = (config.lang || 'ar').toLowerCase() === 'ar' ? 'rtl' : 'ltr';
            const safeRef = escapeHtml(refCode);
            const safeDir = escapeHtml(config.direction || '');
            const safeDate = escapeHtml(new Date().toLocaleDateString());

            win.document.open();
            win.document.write(`<!DOCTYPE html>
<html dir="${dir}">
<head>
    <meta charset="utf-8" />
    <title>${safeRef}</title>
    <style>
        body { font-family: Arial, sans-serif; text-align: center; padding: 16px; margin: 0; }
        .label-box { border: 1px dashed #333; padding: 14px; display: inline-block; }
        .ref { font-weight: bold; font-size: 16px; margin-bottom: 10px; }
        .codes { display: flex; flex-direction: column; align-items: center; gap: 10px; }
        .meta { font-size: 12px; color: #555; margin-top: 10px; }
    </style>
</head>
<body>
    <div class="label-box">
        <div class="ref">${safeRef}</div>
        <div class="codes">
            ${qrImg ? `<img src="${qrImg}" alt="${safeRef}" style="width: 145px; height: 145px;" />` : ''}
            ${barcodeImg ? `<img src="${barcodeImg}" alt="${safeRef}" style="max-width: 250px; height: 60px;" />` : ''}
        </div>
        <div class="meta">${safeDir}${safeDir ? ' · ' : ''}${safeDate}</div>
    </div>
    <script>
        (function () {
            function printNow() { window.focus(); window.print(); }
            window.onafterprint = function () { setTimeout(function () { window.close(); }, 150); };
            var imgs = Array.from(document.images);
            if (!imgs.length) return printNow();
            var left = imgs.length;
            function done() { if (--left <= 0) setTimeout(printNow, 80); }
            imgs.forEach(function (i) { i.complete ? done() : (i.onload = done, i.onerror = done); });
            setTimeout(printNow, 1500);
        })();
    <\/script>
</body>
</html>`);
            win.document.close();
        });
    }


    function printCorrespondenceImageOnly1() {
        const refCode = config.referenceNumber || `CORR-${config.correspondenceId}`;
        const isAr = (config.lang || 'ar').toLowerCase() === 'ar';

        const signedImg = document.querySelector('#aradoOfficialPreview img[alt]');
        const docCanvas = document.getElementById('docSignCanvas');
        const previewImg = document.getElementById('signedDocPreviewImg');

        let imageSrc = '';
        if (signedImg && signedImg.complete && signedImg.naturalWidth > 0) {
            imageSrc = signedImg.currentSrc || signedImg.src;
        } else if (previewImg && previewImg.complete && previewImg.naturalWidth > 0 && !previewImg.closest('.d-none')) {
            imageSrc = previewImg.currentSrc || previewImg.src;
        } else if (docCanvas && docCanvas.width > 0 && docCanvas.height > 0) {
            imageSrc = docCanvas.toDataURL('image/png');
        }

        if (!imageSrc) {
            alert(isAr ? 'لا توجد صورة متاحة للطباعة.' : 'No correspondence image available to print.');
            return;
        }

        const win = window.open('', '_blank', 'width=900,height=1100');
        if (!win) return;

        win.document.write(`
            <html dir="${isAr ? 'rtl' : 'ltr'}">
            <head>
                <title>${refCode}</title>
                <style>
                    @@page { margin: 8mm; }
                    html, body {
                        margin: 0;
                        padding: 0;
                        width: 100%;
                        height: 100%;
                        display: flex;
                        align-items: center;
                        justify-content: center;
                        background: #fff;
                    }
                    img {
                        max-width: 100%;
                        max-height: 100%;
                        object-fit: contain;
                        display: block;
                    }
                </style>
            </head>
            <body>
                <img src="${imageSrc}" alt="${refCode}" />
                <script>
                    const img = document.images[0];
                    const go = () => { window.focus(); window.print(); window.close(); };
                    if (img.complete) go();
                    else { img.onload = go; img.onerror = go; }
                <\/script>
            </body>
            </html>
        `);
        win.document.close();
    }


    function printCorrespondenceImageOnly() {
        const refCode = config.referenceNumber || `CORR-${config.correspondenceId}`;
        const isAr = (config.lang || 'ar').toLowerCase() === 'ar';

        const candidates = [
            ...document.querySelectorAll('#aradoOfficialPreview img[data-role="signed-doc"]'),
            document.getElementById('officialSignedDocImg'),
            ...document.querySelectorAll('#aradoOfficialPreview img'),
            document.getElementById('signedDocPreviewImg')
        ].filter(Boolean);

        const images = [];
        const seen = new Set();

        for (const img of candidates) {
            if (img.closest('.d-none')) continue;
            if (!img.complete || img.naturalWidth <= 0) continue;

            const src = img.currentSrc || img.getAttribute('src') || '';
            if (!src) continue;

            const idMatch = src.match(/\/PreviewAttachment\/(\d+)|[?&]id=(\d+)/i);
            const key = idMatch ? `att:${idMatch[1] || idMatch[2]}` : src.split('?')[0];
            if (seen.has(key)) continue;
            seen.add(key);

            images.push({
                src,
                alt: img.getAttribute('alt') || refCode
            });
        }

        const docCanvas = document.getElementById('docSignCanvas');
        if (images.length === 0 && docCanvas && docCanvas.width > 0 && docCanvas.height > 0) {
            try {
                images.push({
                    src: docCanvas.toDataURL('image/png'),
                    alt: refCode
                });
            } catch {
                // تجاهل في حال كان الكانفاس ملوثًا بـ CORS
            }
        }

        if (images.length === 0) {
            alert(isAr ? 'لا توجد صور موقّعة متاحة للطباعة.' : 'No signed images available to print.');
            return;
        }

        const win = window.open('', '_blank', 'width=960,height=1150');
        if (!win) return;

        const itemsHtml = images.map((item, idx) => `
            <section class="page-item">
                <div class="caption">${refCode} · #${idx + 1} (${item.alt})</div>
                <img src="${item.src}" alt="${item.alt}" />
            </section>
        `).join('');

        win.document.write(`<!DOCTYPE html>
<html dir="${isAr ? 'rtl' : 'ltr'}">
<head>
    <meta charset="utf-8" />
    <title>${refCode}</title>
    <style>
        @page {
            size: A4 portrait;
            margin: 8mm;
        }
        * { box-sizing: border-box; }
        html, body {
            margin: 0;
            padding: 0;
            background: #fff;
            font-family: Tahoma, Arial, sans-serif;
        }
        .page-item {
            margin: 0;
            padding: 0;
            text-align: center;
            break-inside: avoid;
            page-break-inside: avoid;
        }
        .page-item + .page-item {
            break-before: page;
            page-break-before: always;
        }
        .caption {
            font-size: 11px;
            color: #475569;
            margin: 0 0 4mm 0;
        }
        .page-item img {
            display: block;
            max-width: 100%;
            max-height: 255mm;
            width: auto;
            height: auto;
            margin: 0 auto;
            object-fit: contain;
        }
    </style>
</head>
<body>${itemsHtml}<script>
    (function () {
        const imgs = Array.from(document.images);
        let printed = false;
        const triggerPrint = () => {
            if (printed) return;
            printed = true;
            window.focus();
            window.print();
        };
        if (!imgs.length) {
            triggerPrint();
            return;
        }
        let left = imgs.length;
        const doneOne = () => {
            left -= 1;
            if (left <= 0) setTimeout(triggerPrint, 120);
        };
        imgs.forEach(img => {
            if (img.complete) doneOne();
            else {
                img.addEventListener('load', doneOne, { once: true });
                img.addEventListener('error', doneOne, { once: true });
            }
        });
        setTimeout(triggerPrint, 2500);
    })();
<\/script></body>
</html>`);
        win.document.close();
    }

    window.printCorrespondenceImageOnly = printCorrespondenceImageOnly;


    function renderQrcanv(canvasEl, text) {
        if (!canvasEl || !text) return;
        const ctx = canvasEl.getContext('2d');
        if (!ctx) return;

        const matrix = buildQrMatrix(text);
        const modules = matrix.length;
        const quietZone = 2;
        const size = 150;
        const cellSize = size / (modules + quietZone * 2);

        canvasEl.width = size;
        canvasEl.height = size;

        ctx.fillStyle = '#ffffff';
        ctx.fillRect(0, 0, size, size);

        ctx.fillStyle = '#0f172a';
        for (let r = 0; r < modules; r++) {
            for (let c = 0; c < modules; c++) {
                if (matrix[r][c]) {
                    const x = Math.round((c + quietZone) * cellSize);
                    const y = Math.round((r + quietZone) * cellSize);
                    const w = Math.ceil(cellSize);
                    const h = Math.ceil(cellSize);
                    ctx.fillRect(x, y, w, h);
                }
            }
        }
    }


    function initCreateBarcodeModuleold() {
        const configEl = document.getElementById('correspondenceCreateBarcodeConfig');
        const canvasEl = document.getElementById('createCorrespondenceBarcodeCanvas');
        const refTextEl = document.getElementById('createBarcodeRefText');
        const btnPrint = document.getElementById('btnPrintCreateBarcode');

        if (!canvasEl) return;

        const docType = configEl?.dataset.docType || 'CORR';
        const refInputId = configEl?.dataset.refInputId || 'ReferenceNumber';
        const empInputId = configEl?.dataset.empInputId || 'CurrentAssignedEmpCode';
        const deptInputId = configEl?.dataset.deptInputId || 'OriginDepartmentId';
        const lang = (configEl?.dataset.lang || config.lang || 'ar').toLowerCase();
        const refInput = document.getElementById(refInputId);
        const empInput = document.getElementById(empInputId);
        const deptInput = document.getElementById(deptInputId);
        function getCurrentCode() {
            const typedRef = refInput?.value?.trim();
            if (typedRef) return typedRef;

            const deptVal = deptInput?.value?.trim();
            const empVal = empInput?.value?.trim();
            const parts = [docType];
            if (deptVal) parts.push(`D${deptVal}`);
            if (empVal) parts.push(`E${empVal}`);
            return parts.length > 1 ? parts.join('-') : `${docType}-DRAFT`;
        }
        function refreshBarcode() {
            const code = getCurrentCode();
            if (refTextEl) refTextEl.textContent = code;
            renderLinearBarcode(canvasEl, code);
        }

        refreshBarcode();

        refInput?.addEventListener('input', refreshBarcode);
        refInput?.addEventListener('change', refreshBarcode);
        empInput?.addEventListener('input', refreshBarcode);
        empInput?.addEventListener('change', refreshBarcode);
        deptInput?.addEventListener('input', refreshBarcode);
        deptInput?.addEventListener('change', refreshBarcode);
        window.addEventListener('resize', refreshBarcode);

        btnPrint?.addEventListener('click', () => {
            const code = getCurrentCode();
            const imgData = canvasEl.toDataURL('image/png') || '';
            const win = window.open('', '_blank', 'width=420,height=280');
            if (!win) return;

            win.document.write(`
                <html dir="${lang === 'ar' ? 'rtl' : 'ltr'}">
                <head>
                    <title>${code}</title>
                    <style>
                        body { font-family: Arial, sans-serif; text-align: center; padding: 16px; }
                        .label-box { border: 1px dashed #333; padding: 12px; display: inline-block; }
                        .ref { font-weight: bold; font-size: 16px; margin-bottom: 6px; }
                        .meta { font-size: 12px; color: #555; margin-top: 6px; }
                    </style>
                </head>
                <body>
                    <div class="label-box">
                        <div class="ref">${code}</div>
                        ${imgData ? `<img src="${imgData}" style="max-width: 260px; height: 56px;" />` : ''}
                        <div class="meta">${docType} · ${new Date().toLocaleDateString()}</div>
                    </div>
                    <script>window.onload = () => { window.print(); window.close(); };<\/script>
                </body>
                </html>
            `);


            win.document.close();
        });
    }

    function initCreateBarcodeModule() {
        const configEl = document.getElementById('correspondenceCreateBarcodeConfig');
        const barcodeCanvas = document.getElementById('createCorrespondenceBarcodeCanvas');
        const qrCanvas = document.getElementById('createCorrespondenceQrCanvas');
        const barcodeBox = document.getElementById('createBarcodeBox');
        const qrBox = document.getElementById('createQrBox');
        const refTextEl = document.getElementById('createBarcodeRefText');
        const btnPrint = document.getElementById('btnPrintCreateBarcode');

        if (!barcodeCanvas && !qrCanvas) return;

        const docType = configEl?.dataset.docType || 'CORR';
        const refInputId = configEl?.dataset.refInputId || 'ReferenceNumber';
        const empInputId = configEl?.dataset.empInputId || 'CurrentAssignedEmpCode';
        const deptInputId = configEl?.dataset.deptInputId || 'OriginDepartmentId';
        const fallbackLang = typeof config !== 'undefined' && config?.lang ? config.lang : 'ar';
        const lang = (configEl?.dataset.lang || fallbackLang).toLowerCase();

        const refInput = document.getElementById(refInputId);
        const empInput = document.getElementById(empInputId);
        const deptInput = document.getElementById(deptInputId);
        const modeInputs = Array.from(document.querySelectorAll('input[name="createTrackMode"]'));

        function getSelectedMode() {
            return modeInputs.find(r => r.checked)?.value || 'barcode';
        }

        function getCurrentCode() {
            const typedRef = refInput?.value?.trim();
            if (typedRef) return typedRef;

            const deptVal = deptInput?.value?.trim();
            const empVal = empInput?.value?.trim();
            const parts = [docType];
            if (deptVal) parts.push(`D${deptVal}`);
            if (empVal) parts.push(`E${empVal}`);
            return parts.length > 1 ? parts.join('-') : `${docType}-DRAFT`;
        }

        function applyModeVisibility(mode) {
            const showBarcode = mode === 'barcode' || mode === 'both';
            const showQr = mode === 'qr' || mode === 'both';

            barcodeBox?.classList.toggle('d-none', !showBarcode);
            qrBox?.classList.toggle('d-none', !showQr);
        }

        function refreshCodes() {
            const mode = getSelectedMode();
            const code = getCurrentCode();
            const today = new Date().toISOString().slice(0, 10);
            const qrPayload = `TYPE:${docType}|CODE:${code}|DT:${today}`;

            applyModeVisibility(mode);
            if (refTextEl) refTextEl.textContent = code;

            requestAnimationFrame(() => {
                if (barcodeCanvas && typeof renderLinearBarcode === 'function') {
                    renderLinearBarcode(barcodeCanvas, code);
                }
                if (qrCanvas && typeof renderQrcanv === 'function') {
                    renderQrcanv(qrCanvas, qrPayload);
                }
            });
        }

        refreshCodes();

        modeInputs.forEach(radio => radio.addEventListener('change', refreshCodes));
        [refInput, empInput, deptInput].forEach(el => {
            el?.addEventListener('input', refreshCodes);
            el?.addEventListener('change', refreshCodes);
        });
        window.addEventListener('resize', refreshCodes);

        btnPrint?.addEventListener('click', () => {
            const mode = getSelectedMode();
            const code = getCurrentCode();
            const showBarcode = mode === 'barcode' || mode === 'both';
            const showQr = mode === 'qr' || mode === 'both';

            const barcodeImg = showBarcode && barcodeCanvas ? barcodeCanvas.toDataURL('image/png') : '';
            const qrImg = showQr && qrCanvas ? qrCanvas.toDataURL('image/png') : '';

            const win = window.open('', '_blank', 'width=440,height=340');
            if (!win) return;

            win.document.write(`
                <html dir="${lang === 'ar' ? 'rtl' : 'ltr'}">
                <head>
                    <title>${code}</title>
                    <style>
                        body { font-family: Arial, sans-serif; text-align: center; padding: 16px; }
                        .label-box { border: 1px dashed #333; padding: 14px; display: inline-block; }
                        .ref { font-weight: bold; font-size: 16px; margin-bottom: 8px; }
                        .codes { display: flex; gap: 14px; align-items: center; justify-content: center; flex-wrap: wrap; }
                        .meta { font-size: 12px; color: #555; margin-top: 8px; }
                    </style>
                </head>
                <body>
                    <div class="label-box">
                        <div class="ref">${code}</div>
                        <div class="codes">
                            ${barcodeImg ? `<img src="${barcodeImg}" style="max-width: 240px; height: 56px;" />` : ''}
                            ${qrImg ? `<img src="${qrImg}" style="width: 130px; height: 130px;" />` : ''}
                        </div>
                        <div class="meta">${docType} · ${new Date().toLocaleDateString()}</div>
                    </div>
                    <script>window.onload = () => { window.print(); window.close(); };<\/script>
                </body>
                </html>
            `);
            win.document.close();
        });
    }

    function extractScannedCode(rawValue) {
        if (!rawValue) return '';
        const clean = rawValue.trim();

        const codeMatch = clean.match(/CODE:([^|]+)/i);
        if (codeMatch && codeMatch[1]) {
            return codeMatch[1].trim();
        }
        return clean;
    }







    function initCameraAttachmentCapture(options) {
        if (!options) return;

        const fileInput = document.getElementById(options.fileInputId);
        const btnStartCam = document.getElementById(options.startBtnId);
        const btnCapture = document.getElementById(options.captureBtnId);
        const btnStopCam = document.getElementById(options.stopBtnId);
        const camWrapper = document.getElementById(options.previewWrapperId);
        const videoEl = document.getElementById(options.videoId);
        const canvasEl = document.getElementById(options.canvasId);
        const pagesListEl = document.getElementById(options.pagesListId);

        if (!fileInput || !btnStartCam || !btnCapture || !btnStopCam || !videoEl || !canvasEl || !pagesListEl) {
            return;
        }

        if (btnStartCam.dataset.camBound === '1') return;
        btnStartCam.dataset.camBound = '1';

        const isAr = (options.lang || config.lang || 'ar').toLowerCase() === 'ar';
        const filePrefix = options.filePrefix || 'scan_page_';
        let mediaStream = null;
        const capturedTransfer = new DataTransfer();

        function syncCapturedFilesToInput() {
            const combined = new DataTransfer();

            Array.from(fileInput.files || []).forEach(f => {
                if (!f.name.startsWith(filePrefix)) {
                    combined.items.add(f);
                }
            });

            Array.from(capturedTransfer.files).forEach(f => {
                combined.items.add(f);
            });

            fileInput.files = combined.files;
        }

        function renderCapturedPages() {
            pagesListEl.innerHTML = '';

            Array.from(capturedTransfer.files).forEach((file, index) => {
                const url = URL.createObjectURL(file);
                const card = document.createElement('div');
                card.className = 'border rounded p-2 bg-white text-center';
                card.style.width = '130px';

                card.innerHTML = `
                    <img src="${url}" alt="${file.name}" class="img-thumbnail mb-1" style="height: 80px; object-fit: cover; width: 100%;" />
                    <div class="small text-truncate mb-1" title="${file.name}">${file.name}</div>
                    <button type="button" class="btn btn-sm btn-outline-danger py-0 px-2" data-remove-idx="${index}">
                        ${isAr ? 'حذف' : 'Remove'}
                    </button>
                `;

                card.querySelector('[data-remove-idx]')?.addEventListener('click', () => {
                    const nextTransfer = new DataTransfer();
                    Array.from(capturedTransfer.files).forEach((f, i) => {
                        if (i !== index) nextTransfer.items.add(f);
                    });
                    capturedTransfer.items.clear();
                    Array.from(nextTransfer.files).forEach(f => capturedTransfer.items.add(f));
                    URL.revokeObjectURL(url);
                    syncCapturedFilesToInput();
                    renderCapturedPages();
                });

                pagesListEl.appendChild(card);
            });
        }

        async function stopCamera() {
            if (mediaStream) {
                mediaStream.getTracks().forEach(track => track.stop());
                mediaStream = null;
            }
            if (videoEl) videoEl.srcObject = null;
            camWrapper?.classList.add('d-none');
            btnCapture?.classList.add('d-none');
            btnStopCam?.classList.add('d-none');
            btnStartCam?.classList.remove('d-none');
        }

        btnStartCam.addEventListener('click', async () => {
            if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
                alert(isAr
                    ? 'المتصفح لا يدعم تشغيل الكاميرا مباشرة أو يتطلب HTTPS.'
                    : 'Browser does not support camera access or requires HTTPS.');
                return;
            }

            try {
                await stopCamera();
                mediaStream = await navigator.mediaDevices.getUserMedia({
                    video: { facingMode: { ideal: 'environment' } },
                    audio: false
                });
                videoEl.srcObject = mediaStream;
                await videoEl.play();
                camWrapper?.classList.remove('d-none');
                btnCapture?.classList.remove('d-none');
                btnStopCam?.classList.remove('d-none');
                btnStartCam.classList.add('d-none');
            } catch (err) {
                console.error('Camera start error:', err);
                alert(isAr
                    ? 'تعذر الوصول إلى الكاميرا. تأكدي من إعطاء الصلاحية وعدم استخدام الكاميرا في مكان آخر.'
                    : 'Unable to access camera. Check permissions or whether camera is in use.');
            }
        });

        btnCapture.addEventListener('click', () => {
            if (!videoEl.videoWidth || !videoEl.videoHeight) return;

            canvasEl.width = videoEl.videoWidth;
            canvasEl.height = videoEl.videoHeight;
            const ctx = canvasEl.getContext('2d');
            ctx?.drawImage(videoEl, 0, 0, canvasEl.width, canvasEl.height);

            canvasEl.toBlob((blob) => {
                if (!blob) return;
                const pageNumber = capturedTransfer.files.length + 1;
                const file = new File([blob], `${filePrefix}${pageNumber}.jpg`, { type: 'image/jpeg' });
                capturedTransfer.items.add(file);
                syncCapturedFilesToInput();
                renderCapturedPages();
            }, 'image/jpeg', 0.92);
        });

        btnStopCam.addEventListener('click', stopCamera);
        window.addEventListener('beforeunload', stopCamera);
    }

    function initAllCameraAttachmentCaptures(root = document) {
        root.querySelectorAll('[data-camera-capture-scope]').forEach(container => {
            if (container.dataset.cameraInitialized === 'true') return;
            container.dataset.cameraInitialized = 'true';

            initCameraAttachmentCapture({
                fileInputId: container.dataset.fileInputId,
                startBtnId: container.dataset.startBtnId,
                captureBtnId: container.dataset.captureBtnId,
                stopBtnId: container.dataset.stopBtnId,
                previewWrapperId: container.dataset.previewWrapperId,
                videoId: container.dataset.videoId,
                canvasId: container.dataset.canvasId,
                pagesListId: container.dataset.pagesListId,
                filePrefix: container.dataset.filePrefix,
                lang: container.dataset.lang
            });
        });
    }

    window.initCameraAttachmentCapture = initCameraAttachmentCapture;
    window.initAllCameraAttachmentCaptures = initAllCameraAttachmentCaptures;





    function initCorrespondenceScanModulesخخخخخخخ() {
        document.querySelectorAll('[data-scan-scope]').forEach(container => {
            const scope = (container.dataset.scanScope || '').trim();
            if (scope !== 'Incoming' && scope !== 'Outgoing') return;

            const input = container.querySelector('.scan-code-input');
            const btn = container.querySelector('.scan-lookup-btn');
            const resultBox = container.querySelector('.scan-result-box');
            if (!input || !resultBox) return;

            async function handleLookup() {
                const code = extractScannedCode(input.value);
                if (!code) return;

                resultBox.classList.remove('d-none');
                resultBox.innerHTML = `<span class="text-muted">جاري البحث عن الكود...</span>`;

                try {
                    const url = `/Correspondence/ScanLookup?code=${encodeURIComponent(code)}&scope=${encodeURIComponent(scope)}`;
                    const res = await fetch(url, {
                        headers: { 'X-Requested-With': 'XMLHttpRequest' }
                    });
                    const data = await res.json();

                    if (!data.found) {
                        if (scope === 'Incoming') {
                            const extRefInput = document.getElementById('ExternalReferenceNumber');
                            if (extRefInput && !extRefInput.value.trim()) {
                                extRefInput.value = code;
                                extRefInput.dispatchEvent(new Event('change', { bubbles: true }));
                            }

                            const createUrl = `/Correspondence/CreateIncoming?refCode=${encodeURIComponent(code)}`;
                            resultBox.innerHTML = `
                            <div class="text-warning-emphasis fw-semibold mb-2">
                                وارد غير مسجل بالكود: <span dir="ltr">${code}</span>
                            </div>
                            <div class="d-flex gap-2">
                                <button type="button" class="btn btn-sm btn-primary use-scanned-code-btn">
                                    تعبئة الكود في النموذج الحالي
                                </button>
                                <a href="${createUrl}" class="btn btn-sm btn-outline-secondary">
                                    فتح صفحة وارد جديد بالكود
                                </a>
                            </div>
                        `;

                            resultBox.querySelector('.use-scanned-code-btn')?.addEventListener('click', () => {
                                if (extRefInput) {
                                    extRefInput.value = code;
                                    extRefInput.focus();
                                    extRefInput.scrollIntoView({ behavior: 'smooth', block: 'center' });
                                }
                            });
                        } else {
                            resultBox.innerHTML = `
                            <div class="text-danger fw-semibold">
                                لا يوجد صادر مسجل بالكود: <span dir="ltr">${code}</span>
                            </div>
                        `;
                        }
                        return;
                    }

                    resultBox.innerHTML = `
                    <div class="fw-bold mb-1">${data.referenceNumber || code} — ${data.subject || ''}</div>
                    <div class="text-muted mb-2">الحالة: ${data.status || '-'}</div>
                    <div class="d-flex gap-2">
                        <button type="button" class="btn btn-sm btn-success confirm-receive-btn" data-id="${data.id}">
                            تأكيد الاستلام
                        </button>
                        <a href="/Correspondence/Details/${data.id}" class="btn btn-sm btn-outline-primary">
                            فتح التفاصيل
                        </a>
                    </div>
                `;

                    resultBox.querySelector('.confirm-receive-btn')?.addEventListener('click', async (e) => {
                        const id = e.currentTarget.dataset.id;
                        const recRes = await fetch(`/Correspondence/ConfirmReceipt/${id}`, {
                            method: 'POST',
                            headers: { 'X-Requested-With': 'XMLHttpRequest' }
                        });
                        const recData = await recRes.json();

                        if (recData.success) {
                            resultBox.innerHTML = `<div class="text-success fw-semibold">تم تأكيد الاستلام بنجاح.</div>`;
                            input.value = '';
                            input.focus();
                        } else {
                            resultBox.innerHTML = `<div class="text-danger">تعذر تأكيد الاستلام.</div>`;
                        }
                    });
                } catch {
                    resultBox.innerHTML = `<div class="text-danger">حدث خطأ أثناء البحث عن الكود.</div>`;
                }
            }

            input.addEventListener('keydown', (e) => {
                if (e.key === 'Enter') {
                    e.preventDefault();
                    handleLookup();
                }
            });

            btn?.addEventListener('click', handleLookup);
        });



    }
    function initCorrespondenceScanModules() {
        const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';

        document.querySelectorAll('[data-scan-scope]').forEach(container => {
            const rawScope = (container.dataset.scanScope || '').trim();
            const normalizedScope = rawScope.replace(/\s+/g, '');
            const allowedScopes = ['Incoming', 'Outgoing', 'Internal', 'InternalMemo'];
            if (!allowedScopes.includes(normalizedScope)) return;

            const input = container.querySelector('.scan-code-input');
            const btn = container.querySelector('.scan-lookup-btn');
            const resultBox = container.querySelector('.scan-result-box');
            if (!input || !resultBox) return;

            async function handleLookup() {
                const code = extractScannedCode(input.value);
                if (!code) return;

                resultBox.classList.remove('d-none');
                resultBox.innerHTML = `<span class="text-muted">جاري البحث عن الكود...</span>`;

                try {
                    const url = `/Correspondence/ScanLookup?code=${encodeURIComponent(code)}&scope=${encodeURIComponent(normalizedScope)}`;
                    const res = await fetch(url, {
                        headers: { 'X-Requested-With': 'XMLHttpRequest' }
                    });
                    const data = await res.json();

                    if (!data.found) {
                        if (normalizedScope === 'Incoming') {
                            const extRefInput = document.getElementById('ExternalReferenceNumber');
                            if (extRefInput && !extRefInput.value.trim()) {
                                extRefInput.value = code;
                                extRefInput.dispatchEvent(new Event('change', { bubbles: true }));
                            }

                            const createUrl = `/Correspondence/CreateIncoming?refCode=${encodeURIComponent(code)}`;
                            resultBox.innerHTML = `
                            <div class="text-warning-emphasis fw-semibold mb-2">
                                وارد غير مسجل بالكود: <span dir="ltr">${code}</span>
                            </div>
                            <div class="d-flex gap-2">
                                <button type="button" class="btn btn-sm btn-primary use-scanned-code-btn">
                                    تعبئة الكود في النموذج الحالي
                                </button>
                                <a href="${createUrl}" class="btn btn-sm btn-outline-secondary">
                                    فتح صفحة وارد جديد بالكود
                                </a>
                            </div>
                        `;

                            resultBox.querySelector('.use-scanned-code-btn')?.addEventListener('click', () => {
                                if (extRefInput) {
                                    extRefInput.value = code;
                                    extRefInput.focus();
                                    extRefInput.scrollIntoView({ behavior: 'smooth', block: 'center' });
                                }
                            });
                        } else if (normalizedScope === 'Outgoing') {
                            resultBox.innerHTML = `
                            <div class="text-danger fw-semibold">
                                لا يوجد صادر مسجل بالكود: <span dir="ltr">${code}</span>
                            </div>
                        `;
                        } else {
                            resultBox.innerHTML = `
                            <div class="text-warning-emphasis fw-semibold">
                                لا توجد مذكرة أو تعميم داخلي مسجل بالكود: <span dir="ltr">${code}</span>
                            </div>
                        `;
                        }
                        return;
                    }

                    resultBox.innerHTML = `
                    <div class="fw-bold mb-1">${data.referenceNumber || code} — ${data.subject || ''}</div>
                    <div class="text-muted mb-2">الحالة: ${data.status || '-'}</div>
                    <div class="d-flex gap-2">
                        <button type="button" class="btn btn-sm btn-success confirm-receive-btn" data-id="${data.id}">
                            تأكيد الاستلام
                        </button>
                        <a href="/Correspondence/Details/${data.id}" class="btn btn-sm btn-outline-primary">
                            فتح التفاصيل
                        </a>
                    </div>
                `;

                    resultBox.querySelector('.confirm-receive-btn')?.addEventListener('click', async (e) => {
                        const id = e.currentTarget.dataset.id;
                        const headers = { 'X-Requested-With': 'XMLHttpRequest' };
                        if (token) headers['RequestVerificationToken'] = token;

                        const recRes = await fetch(`/Correspondence/ConfirmReceipt/${id}`, {
                            method: 'POST',
                            headers
                        });
                        const recData = await recRes.json().catch(() => ({}));

                        if (recData.success) {
                            resultBox.innerHTML = `<div class="text-success fw-semibold">تم تأكيد الاستلام بنجاح.</div>`;
                            input.value = '';
                            input.focus();
                        } else {
                            resultBox.innerHTML = `<div class="text-danger">تعذر تأكيد الاستلام.</div>`;
                        }
                    });
                } catch {
                    resultBox.innerHTML = `<div class="text-danger">حدث خطأ أثناء البحث عن الكود.</div>`;
                }
            }

            input.addEventListener('keydown', (e) => {
                if (e.key === 'Enter') {
                    e.preventDefault();
                    handleLookup();
                }
            });

            btn?.addEventListener('click', handleLookup);
        });
    }
    function refreshCodes() {
        const mode = getSelectedMode();
        const code = getCurrentCode();
        const today = new Date().toISOString().slice(0, 10);
        const qrPayload = `TYPE:${docType}|CODE:${code}|DT:${today}`;

        applyModeVisibility(mode);
        if (refTextEl) refTextEl.textContent = code;

        requestAnimationFrame(() => {
            if (barcodeCanvas && typeof renderLinearBarcode === 'function') {
                renderLinearBarcode(barcodeCanvas, code);
            }
            if (qrCanvas && typeof renderQrcanv === 'function') {
                renderQrcanv(qrCanvas, qrPayload);
            }
        });
    }

    function fitTextWithEllipsis(ctx, text, maxWidth) {
        const clean = String(text || '').trim();
        if (!clean || ctx.measureText(clean).width <= maxWidth) return clean;
        let lo = 0;
        let hi = clean.length;
        while (lo < hi) {
            const mid = Math.ceil((lo + hi) / 2);
            const candidate = `${clean.slice(0, mid)}…`;
            if (ctx.measureText(candidate).width <= maxWidth) lo = mid;
            else hi = mid - 1;
        }
        return lo > 0 ? `${clean.slice(0, lo)}…` : '…';
    }
    function drawTemplateSheetOnCanvasoldddd(canvas, cfg) {
        canvas.width = 900;
        canvas.height = 1240;
        const ctx = canvas.getContext('2d');
        if (!ctx) return;

        const accent = cfg.stampColor || '#155b4b';
        const marginX = 56;
        const innerWidth = canvas.width - marginX * 2;

        // 1) خلفية بيضاء + إطار خارجي مزدوج
        ctx.save();
        ctx.fillStyle = '#ffffff';
        ctx.fillRect(0, 0, canvas.width, canvas.height);

        ctx.strokeStyle = accent;
        ctx.lineWidth = 4;
        ctx.strokeRect(24, 24, canvas.width - 48, canvas.height - 48);

        ctx.strokeStyle = '#cbd5e1';
        ctx.lineWidth = 1;
        ctx.strokeRect(34, 34, canvas.width - 68, canvas.height - 68);

        // شريط علوي رسمي
        ctx.fillStyle = accent;
        ctx.fillRect(24, 24, canvas.width - 48, 12);

        // 2) علامة مائية خفيفة للختم (إن وجد)
        const rawStamp = (cfg.stampText || '').trim();
        if (rawStamp) {
            ctx.save();
            ctx.translate(canvas.width / 2, canvas.height / 2 + 40);
            ctx.rotate(-0.28);
            ctx.globalAlpha = 0.06;
            ctx.fillStyle = accent;
            ctx.font = 'bold 36px Tahoma, Arial, sans-serif';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            const wmText = fitTextWithEllipsis(ctx, rawStamp, 540);
            ctx.fillText(wmText, 0, 0);
            ctx.restore();
        }



        // مساعد لف النصوص الطويلة داخل العرض المتاح
        function drawWrappedRtl(text, xRight, yStart, maxWidth, lineHeight, maxLines = 12) {
            const paragraphs = String(text || '').split(/\r?\n/);
            let y = yStart;
            let drawn = 0;

            ctx.direction = 'rtl';
            ctx.textAlign = 'right';
            ctx.textBaseline = 'top';

            for (const para of paragraphs) {
                const words = para.trim().split(/\s+/).filter(Boolean);
                if (!words.length) {
                    y += Math.round(lineHeight * 0.6);
                    continue;
                }

                let current = '';
                for (const word of words) {
                    const candidate = current ? `${current} ${word}` : word;
                    if (ctx.measureText(candidate).width <= maxWidth) {
                        current = candidate;
                    } else {
                        if (current) {
                            ctx.fillText(current, xRight, y);
                            y += lineHeight;
                            drawn++;
                            if (drawn >= maxLines) return y;
                        }
                        // لو كلمة واحدة أطول من العرض (مثل ااااااا) نقسمها بالحروف
                        if (ctx.measureText(word).width > maxWidth) {
                            let chunk = '';
                            for (const ch of word) {
                                const c2 = chunk + ch;
                                if (ctx.measureText(c2).width <= maxWidth) {
                                    chunk = c2;
                                } else {
                                    ctx.fillText(chunk, xRight, y);
                                    y += lineHeight;
                                    drawn++;
                                    if (drawn >= maxLines) return y;
                                    chunk = ch;
                                }
                            }
                            current = chunk;
                        } else {
                            current = word;
                        }
                    }
                }

                if (current) {
                    ctx.fillText(current, xRight, y);
                    y += lineHeight;
                    drawn++;
                    if (drawn >= maxLines) return y;
                }
            }
            return y;
        }

        // 3) الهيدر (يمين: ARADO، يسار: شارة الختم المحدودة العرض)
        const headerTop = 64;
        let stampBoxWidth = 0;
        if (rawStamp) {
            const stampX = marginX;
            const stampY = headerTop + 4;
            const stampH = 40;
            stampBoxWidth = 230;

            ctx.save();
            ctx.fillStyle = accent;
            ctx.beginPath();
            if (ctx.roundRect) ctx.roundRect(stampX, stampY, stampBoxWidth, stampH, 8);
            else ctx.rect(stampX, stampY, stampBoxWidth, stampH);
            ctx.fill();

            ctx.clip();
            ctx.font = 'bold 15px Tahoma, Arial, sans-serif';
            ctx.fillStyle = '#ffffff';
            ctx.direction = 'rtl';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            const shortStamp = fitTextWithEllipsis(ctx, rawStamp, stampBoxWidth - 20);
            ctx.fillText(shortStamp, stampX + stampBoxWidth / 2, stampY + stampH / 2);
            ctx.restore();
        }

        const titleMaxWidth = innerWidth - (stampBoxWidth ? stampBoxWidth + 24 : 0);
        ctx.fillStyle = '#0f172a';
        ctx.font = 'bold 26px Tahoma, Arial, sans-serif';
        ctx.direction = 'rtl';
        ctx.textAlign = 'right';
        ctx.textBaseline = 'top';
        const titleText = 'المنظمة العربية للتنمية الإدارية (ARADO)';
        const fittedTitle = ctx.measureText(titleText).width > titleMaxWidth
            ? 'ARADO — المنظمة العربية للتنمية الإدارية'
            : titleText;
        ctx.fillText(fittedTitle, canvas.width - marginX, headerTop + 8);

        // بيانات المرجع والتاريخ والقالب
        const metaY = headerTop + 56;
        ctx.fillStyle = '#475569';
        ctx.font = '16px Tahoma, Arial, sans-serif';
        const metaLine = [
            cfg.referenceNumber ? `المرجع: ${cfg.referenceNumber}` : '',
            cfg.createdAt ? `التاريخ: ${cfg.createdAt}` : '',
            cfg.templateName ? `القالب: ${cfg.templateName}` : ''
        ].filter(Boolean).join('   |   ');
        drawWrappedRtl(metaLine, canvas.width - marginX, metaY, innerWidth, 26, 2);

        // خط فاصل تحت الهيدر
        const dividerY = metaY + 54;
        ctx.strokeStyle = accent;
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.moveTo(marginX, dividerY);
        ctx.lineTo(canvas.width - marginX, dividerY);
        ctx.stroke();

        // 4) الموضوع
        let cursorY = dividerY + 28;
        ctx.fillStyle = '#0f172a';
        ctx.font = 'bold 21px Tahoma, Arial, sans-serif';
        cursorY = drawWrappedRtl(`الموضوع: ${cfg.subject || '—'}`, canvas.width - marginX, cursorY, innerWidth, 32, 3);

        // 5) نص الخطاب
        cursorY += 18;
        ctx.fillStyle = '#1e293b';
        ctx.font = '20px Tahoma, Arial, sans-serif';
        const bodyBottomLimit = canvas.height - 235;
        const maxBodyLines = Math.max(4, Math.floor((bodyBottomLimit - cursorY) / 34));
        drawWrappedRtl(cfg.body || '', canvas.width - marginX, cursorY, innerWidth, 34, maxBodyLines);

        // 6) فوتر التوقيع والاعتماد
        const footerY = canvas.height - 175;
        ctx.strokeStyle = '#cbd5e1';
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.moveTo(marginX, footerY);
        ctx.lineTo(canvas.width - marginX, footerY);
        ctx.stroke();

        ctx.fillStyle = '#64748b';
        ctx.font = '17px Tahoma, Arial, sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'top';
        ctx.fillText('التوقيع / الاعتماد الرسمي', marginX + 150, footerY + 18);

        ctx.strokeStyle = '#94a3b8';
        ctx.setLineDash([5, 4]);
        ctx.strokeRect(marginX + 20, footerY + 46, 260, 82);
        ctx.setLineDash([]);

        ctx.restore();
    }

    let cachedAradoLogoImg = null;
    let aradoLogoAttempted = false;

    function resolveTemplatePlaceholders(rawText, cfg) {
        const detailsValue = (cfg.summary || cfg.subject || '—').trim();
        const dateValue = (cfg.createdAt || new Date().toISOString().slice(0, 10)).trim();

        return String(rawText || '')
            .replace(/\[التفاصيل\]/g, detailsValue)
            .replace(/\[التاريخ\]/g, dateValue)
            .replace(/\[الموضوع\]/g, (cfg.subject || '—').trim())
            .replace(/\[المرجع\]/g, (cfg.referenceNumber || `CORR-${cfg.correspondenceId}`).trim());
    }

    function buildContentWithTopic(cfg) {
        const topic = (cfg.subject || '').trim();
        const summary = (cfg.summary || '').trim();
        const detailsValue = (cfg.summary || topic || '—').trim();
        const dateValue = (cfg.createdAt || new Date().toISOString().slice(0, 10)).trim();
        const refValue = (cfg.referenceNumber || `CORR-${cfg.correspondenceId}`).trim();


        let resolvedBody = String(cfg.body || '')
            .replace(/\[التفاصيل\]/g, detailsValue)
            .replace(/\[التاريخ\]/g, dateValue)
            .replace(/\[الموضوع\]/g, topic || '—')
            .replace(/\[المرجع\]/g, refValue)
            .replace(/\[المعلومات أو الموافقة المطلوبة\]/g, summary || topic || 'الإفادة المطلوبة')
            .replace(/\[السبب\]/g, 'استيفاء متطلبات المعاملة')
            .trim();

        if (topic && !resolvedBody.includes(topic)) {
            resolvedBody = `الموضوع: ${topic}\n\n${resolvedBody}`;
        }

        return resolvedBody;
    }

    function drawTemplateSheetOnCanvasooooooooooo(canvas, cfg) {
        canvas.width = 900;
        canvas.height = 1240;
        const ctx = canvas.getContext('2d');
        if (!ctx) return;

        const accent = cfg.stampColor || '#155b4b';
        const marginX = 56;
        const innerWidth = canvas.width - marginX * 2;

        if (cfg.logoUrl && !aradoLogoAttempted) {
            aradoLogoAttempted = true;
            const img = new Image();
            img.onload = () => {
                cachedAradoLogoImg = img;
                if (typeof cfg.onLogoLoaded === 'function') {
                    cfg.onLogoLoaded();
                } else {
                    drawTemplateSheetOnCanvas(canvas, cfg);
                }
            };
            img.onerror = () => {
                cachedAradoLogoImg = null;
            };
            img.src = cfg.logoUrl;
        }

        function drawWrappedRtl(text, xRight, yStart, maxWidth, lineHeight, maxLines = 18) {
            const paragraphs = String(text || '').split(/\r?\n/);
            let y = yStart;
            let drawn = 0;

            ctx.direction = 'rtl';
            ctx.textAlign = 'right';
            ctx.textBaseline = 'top';

            for (const para of paragraphs) {
                const words = para.trim().split(/\s+/).filter(Boolean);
                if (!words.length) {
                    y += Math.round(lineHeight * 0.65);
                    continue;
                }
                let current = '';
                for (const word of words) {
                    const candidate = current ? `${current} ${word}` : word;
                    if (ctx.measureText(candidate).width <= maxWidth) {
                        current = candidate;
                    } else {
                        if (current) {
                            ctx.fillText(current, xRight, y);
                            y += lineHeight;
                            drawn++;
                            if (drawn >= maxLines) return y;
                        }
                        current = word;
                    }
                }
                if (current) {
                    ctx.fillText(current, xRight, y);
                    y += lineHeight;
                    drawn++;
                    if (drawn >= maxLines) return y;
                }
            }
            return y;
        }

        ctx.save();
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        ctx.beginPath();
        ctx.fillStyle = '#ffffff';
        ctx.fillRect(0, 0, canvas.width, canvas.height);

        // إطار مزدوج + شريط علوي
        ctx.strokeStyle = accent;
        ctx.lineWidth = 4;
        ctx.strokeRect(24, 24, canvas.width - 48, canvas.height - 48);

        ctx.strokeStyle = '#cbd5e1';
        ctx.lineWidth = 1;
        ctx.strokeRect(34, 34, canvas.width - 68, canvas.height - 68);

        ctx.fillStyle = accent;
        ctx.fillRect(24, 24, canvas.width - 48, 12);

        // نص أعلى الورقة (إن وُجد)
        const topBannerText = (cfg.topText || '').trim();
        let headerTop = 58;
        if (topBannerText) {
            ctx.fillStyle = '#334155';
            ctx.font = 'bold 14px Tahoma, Arial, sans-serif';
            ctx.direction = 'rtl';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'top';
            ctx.fillText(fitTextWithEllipsis(ctx, topBannerText, innerWidth), canvas.width / 2, 44);
            headerTop = 76;
        }

        // علامة مائية خفيفة
        const rawStamp = (cfg.stampText || '').trim();
        if (rawStamp) {
            ctx.save();
            ctx.translate(canvas.width / 2, canvas.height / 2 + 40);
            ctx.rotate(-0.28);
            ctx.globalAlpha = 0.06;
            ctx.fillStyle = accent;
            ctx.font = 'bold 36px Tahoma, Arial, sans-serif';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            ctx.fillText(fitTextWithEllipsis(ctx, rawStamp, 540), 0, 0);
            ctx.restore();
        }

        // اللوجو الثابت (يمين)
        let logoReservedWidth = 0;
        if (cachedAradoLogoImg) {
            const logoH = 72;
            const ratio = (cachedAradoLogoImg.naturalWidth || 1) / (cachedAradoLogoImg.naturalHeight || 1);
            const logoW = Math.min(110, Math.round(logoH * ratio));
            ctx.drawImage(cachedAradoLogoImg, canvas.width - marginX - logoW, headerTop, logoW, logoH);
            logoReservedWidth = logoW + 16;
        }

        // شارة الختم (يسار)
        let stampBoxWidth = 0;
        if (rawStamp) {
            const stampX = marginX;
            const stampY = headerTop + 6;
            const stampH = 40;
            stampBoxWidth = 220;

            ctx.save();
            ctx.fillStyle = accent;
            ctx.beginPath();
            if (ctx.roundRect) ctx.roundRect(stampX, stampY, stampBoxWidth, stampH, 8);
            else ctx.rect(stampX, stampY, stampBoxWidth, stampH);
            ctx.fill();
            ctx.clip();

            ctx.font = 'bold 15px Tahoma, Arial, sans-serif';
            ctx.fillStyle = '#ffffff';
            ctx.direction = 'rtl';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            ctx.fillText(fitTextWithEllipsis(ctx, rawStamp, stampBoxWidth - 20), stampX + stampBoxWidth / 2, stampY + stampH / 2);
            ctx.restore();
        }

        const titleRightX = canvas.width - marginX - logoReservedWidth;
        ctx.fillStyle = '#0f172a';
        ctx.font = 'bold 24px Tahoma, Arial, sans-serif';
        ctx.direction = 'rtl';
        ctx.textAlign = 'right';
        ctx.textBaseline = 'top';
        ctx.fillText('المنظمة العربية للتنمية الإدارية (ARADO)', titleRightX, headerTop + 6);

        const metaLine = [
            cfg.referenceNumber ? `المرجع: ${cfg.referenceNumber}` : '',
            cfg.createdAt ? `التاريخ: ${cfg.createdAt}` : '',
            cfg.templateName ? `القالب: ${cfg.templateName}` : ''
        ].filter(Boolean).join('   |   ');
        ctx.fillStyle = '#475569';
        ctx.font = '15px Tahoma, Arial, sans-serif';
        drawWrappedRtl(metaLine, titleRightX, headerTop + 44, innerWidth - logoReservedWidth, 24, 2);

        const dividerY = headerTop + 96;
        ctx.strokeStyle = accent;
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.moveTo(marginX, dividerY);
        ctx.lineTo(canvas.width - marginX, dividerY);
        ctx.stroke();

        // سطر القسم والموظف المختص
        const originLabel = (cfg.originDepartmentName || '').trim()
            || ((cfg.originDepartmentId || '').trim() ? `قسم #${String(cfg.originDepartmentId).trim()}` : '');
        const deptLabel = (cfg.departmentName || '').trim()
            || ((cfg.departmentId || '').trim() ? `قسم #${String(cfg.departmentId).trim()}` : '');
        const empLabel = (cfg.employeeName || '').trim()
            || ((cfg.employeeCode || '').trim() ? `موظف #${String(cfg.employeeCode).trim()}` : '');
        const routingLine = [
            originLabel ? `من : ${originLabel}` : '',
            deptLabel ? `الى: ${deptLabel}` : '',
            empLabel ? `الموظف المختص: ${empLabel}` : ''
        ].filter(Boolean).join('   |   ');

        let contentY = dividerY + 24;
        if (routingLine) {
            ctx.fillStyle = '#334155';
            ctx.font = 'bold 16px Tahoma, Arial, sans-serif';
            contentY = drawWrappedRtl(routingLine, canvas.width - marginX, contentY, innerWidth, 28, 2);
            contentY += 12;
        }




        // المحتوى الموحد (الموضوع + النص مع [التفاصيل] و [التاريخ])
        ctx.fillStyle = '#1e293b';
        ctx.font = '20px Tahoma, Arial, sans-serif';
        const contentText = buildContentWithTopic(cfg);
        const bodyBottomLimit = canvas.height - 235;
        const maxBodyLines = Math.max(6, Math.floor((bodyBottomLimit - contentY) / 34));
        drawWrappedRtl(contentText, canvas.width - marginX, contentY, innerWidth, 34, maxBodyLines);

        // الفوتر: التوقيع يسار + الباركود يمين
        // الفوتر: التوقيع يسار + QR Code يمين
        const footerY = canvas.height - 195;
        ctx.strokeStyle = '#cbd5e1';
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.moveTo(marginX, footerY);
        ctx.lineTo(canvas.width - marginX, footerY);
        ctx.stroke();

        ctx.fillStyle = '#64748b';
        ctx.font = '17px Tahoma, Arial, sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'top';
        ctx.fillText('التوقيع / الاعتماد الرسمي', marginX + 150, footerY + 18);

        ctx.strokeStyle = '#94a3b8';
        ctx.setLineDash([5, 4]);
        ctx.strokeRect(marginX + 20, footerY + 46, 260, 96);
        ctx.setLineDash([]);

        const refCode = cfg.referenceNumber || `CORR-${cfg.correspondenceId}`;
        const detailsUrl = cfg.correspondenceId
            ? `${window.location.origin}/Correspondence/Details/${cfg.correspondenceId}`
            : '';
        const qrPayload = detailsUrl && detailsUrl.length <= 34
            ? detailsUrl
            : `ID:${cfg.correspondenceId}|REF:${refCode}|${cfg.createdAt || ''}`;

        const qrSize = 112;
        const qrX = canvas.width - marginX - qrSize - 20;
        const qrY = footerY + 26;

        const existingQrCanvas = document.getElementById('correspondenceQrCanvas');
        if (existingQrCanvas && existingQrCanvas.width > 0) {
            ctx.drawImage(existingQrCanvas, qrX, qrY, qrSize, qrSize);
        } else if (typeof buildQrMatrix === 'function') {
            const tempQr = document.createElement('canvas');
            const matrix = buildQrMatrix(qrPayload);
            const modules = matrix.length;
            const quietZone = 2;
            const size = 150;
            const cellSize = size / (modules + quietZone * 2);
            const qCtx = tempQr.getContext('2d');
            tempQr.width = size;
            tempQr.height = size;
            if (qCtx) {
                qCtx.fillStyle = '#ffffff';
                qCtx.fillRect(0, 0, size, size);
                qCtx.fillStyle = '#0f172a';
                for (let r = 0; r < modules; r++) {
                    for (let c = 0; c < modules; c++) {
                        if (matrix[r][c]) {
                            qCtx.fillRect(
                                Math.round((c + quietZone) * cellSize),
                                Math.round((r + quietZone) * cellSize),
                                Math.ceil(cellSize),
                                Math.ceil(cellSize)
                            );
                        }
                    }
                }
                ctx.drawImage(tempQr, qrX, qrY, qrSize, qrSize);
            }
        }

        ctx.fillStyle = '#0f172a';
        ctx.font = 'bold 13px Tahoma, Arial, sans-serif';
        ctx.textAlign = 'center';
        ctx.fillText(refCode, qrX + qrSize / 2, qrY + qrSize + 6);


    }
    function drawTemplateSheetOnCanvas(canvas, cfg) {
        canvas.width = 900;
        canvas.height = 1240;
        const ctx = canvas.getContext('2d');
        if (!ctx) return;

        const accent = cfg.stampColor || '#155b4b';
        const marginX = 48;
        const innerWidth = canvas.width - marginX * 2;

        if (cfg.logoUrl && !aradoLogoAttempted) {
            aradoLogoAttempted = true;
            const img = new Image();
            img.onload = () => {
                cachedAradoLogoImg = img;
                if (typeof cfg.onLogoLoaded === 'function') {
                    cfg.onLogoLoaded();
                } else {
                    drawTemplateSheetOnCanvas(canvas, cfg);
                }
            };
            img.onerror = () => {
                cachedAradoLogoImg = null;
            };
            img.src = cfg.logoUrl;
        }

        function drawWrappedRtl(text, xRight, yStart, maxWidth, lineHeight, maxLines = 18, fontSpec = null) {
            const prevFont = ctx.font;
            if (fontSpec) ctx.font = fontSpec;

            const paragraphs = String(text || '').split(/\r?\n/);
            let y = yStart;
            let drawn = 0;

            ctx.direction = 'rtl';
            ctx.textAlign = 'right';
            ctx.textBaseline = 'top';

            for (const para of paragraphs) {
                const words = para.trim().split(/\s+/).filter(Boolean);
                if (!words.length) {
                    y += Math.round(lineHeight * 0.55);
                    continue;
                }
                let current = '';
                for (const word of words) {
                    const candidate = current ? `${current} ${word}` : word;
                    if (ctx.measureText(candidate).width <= maxWidth) {
                        current = candidate;
                    } else {
                        if (current) {
                            ctx.fillText(current, xRight, y);
                            y += lineHeight;
                            drawn++;
                            if (drawn >= maxLines) {
                                ctx.font = prevFont;
                                return y;
                            }
                        }
                        current = word;
                    }
                }
                if (current) {
                    ctx.fillText(current, xRight, y);
                    y += lineHeight;
                    drawn++;
                    if (drawn >= maxLines) {
                        ctx.font = prevFont;
                        return y;
                    }
                }
            }

            ctx.font = prevFont;
            return y;
        }

        ctx.save();
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        ctx.fillStyle = '#ffffff';
        ctx.fillRect(0, 0, canvas.width, canvas.height);

        // إطار خارجي + شريط علوي
        ctx.strokeStyle = accent;
        ctx.lineWidth = 3;
        ctx.strokeRect(22, 22, canvas.width - 44, canvas.height - 44);
        ctx.fillStyle = accent;
        ctx.fillRect(22, 22, canvas.width - 44, 10);

        // علامة مائية خفيفة للختم
        const rawStamp = (cfg.stampText || '').trim();
        if (rawStamp) {
            ctx.save();
            ctx.translate(canvas.width / 2, canvas.height / 2 + 30);
            ctx.rotate(-0.28);
            ctx.globalAlpha = 0.06;
            ctx.fillStyle = accent;
            ctx.font = 'bold 38px Tahoma, Arial, sans-serif';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            ctx.fillText(fitTextWithEllipsis(ctx, rawStamp, 540), 0, 0);
            ctx.restore();
        }

        // ==========================================
        // Header رسمي (عربي يمين / لوجو وسط / إنجليزي يسار)
        // ==========================================
        const headerY = 48;
        const logoSize = 86;
        const logoX = (canvas.width - logoSize) / 2;

        if (cachedAradoLogoImg) {
            ctx.drawImage(cachedAradoLogoImg, logoX, headerY, logoSize, logoSize);
        } else {
            ctx.save();
            ctx.strokeStyle = '#cbd5e1';
            ctx.strokeRect(logoX, headerY, logoSize, logoSize);
            ctx.fillStyle = '#64748b';
            ctx.font = 'bold 12px Arial, sans-serif';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            ctx.fillText('ARADO', logoX + logoSize / 2, headerY + logoSize / 2);
            ctx.restore();
        }

        // عربي (يمين)
        ctx.save();
        ctx.fillStyle = '#0f172a';
        ctx.font = 'bold 19px Tahoma, Arial, sans-serif';
        ctx.direction = 'rtl';
        ctx.textAlign = 'right';
        ctx.textBaseline = 'top';
        ctx.fillText('المنظمة العربية للتنمية الإدارية', canvas.width - marginX, headerY + 12);
        ctx.fillStyle = '#475569';
        ctx.font = '14px Tahoma, Arial, sans-serif';
        ctx.fillText('منظمة منبثقة من جامعة الدول العربية', canvas.width - marginX, headerY + 40);
        ctx.restore();

        // إنجليزي (يسار)
        ctx.save();
        ctx.fillStyle = '#0f172a';
        ctx.font = 'bold 16px Arial, sans-serif';
        ctx.direction = 'ltr';
        ctx.textAlign = 'left';
        ctx.textBaseline = 'top';
        ctx.fillText('ARAB ADMINISTRATIVE', marginX, headerY + 14);
        ctx.fillText('DEVELOPMENT ORGANIZATION', marginX, headerY + 36);
        ctx.restore();

        // صندوق الرقم / التاريخ / المرفقات (يسار تحت الهيدر)
        const metaBoxW = 245;
        const metaBoxH = 68;
        const metaBoxX = marginX;
        const metaBoxY = headerY + 98;
        const refCode = cfg.referenceNumber || `CORR-${cfg.correspondenceId}`;
        const dateText = cfg.createdAt || '';
        const attachText = (cfg.attachmentsSummary || 'بدون').trim();

        ctx.save();
        ctx.strokeStyle = '#64748b';
        ctx.lineWidth = 1;
        ctx.strokeRect(metaBoxX, metaBoxY, metaBoxW, metaBoxH);
        ctx.fillStyle = '#1e293b';
        ctx.font = '13px Tahoma, Arial, sans-serif';
        ctx.direction = 'rtl';
        ctx.textAlign = 'right';
        ctx.textBaseline = 'top';
        ctx.fillText(fitTextWithEllipsis(ctx, `الرقم: ${refCode}`, metaBoxW - 16), metaBoxX + metaBoxW - 8, metaBoxY + 8);
        ctx.fillText(fitTextWithEllipsis(ctx, `التاريخ: ${dateText}`, metaBoxW - 16), metaBoxX + metaBoxW - 8, metaBoxY + 28);
        ctx.fillText(fitTextWithEllipsis(ctx, `المرفقات: ${attachText}`, metaBoxW - 16), metaBoxX + metaBoxW - 8, metaBoxY + 48);
        ctx.restore();

        // شارة الختم (يمين بمحاذاة صندوق البيانات)
        if (rawStamp) {
            const stampW = 215;
            const stampH = 36;
            const stampX = canvas.width - marginX - stampW;
            const stampY = metaBoxY + 16;

            ctx.save();
            ctx.fillStyle = accent;
            ctx.beginPath();
            if (ctx.roundRect) ctx.roundRect(stampX, stampY, stampW, stampH, 6);
            else ctx.rect(stampX, stampY, stampW, stampH);
            ctx.fill();
            ctx.fillStyle = '#ffffff';
            ctx.font = 'bold 14px Tahoma, Arial, sans-serif';
            ctx.direction = 'rtl';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            ctx.fillText(fitTextWithEllipsis(ctx, rawStamp, stampW - 16), stampX + stampW / 2, stampY + stampH / 2);
            ctx.restore();
        }

        const dividerY = metaBoxY + metaBoxH + 14;
        ctx.strokeStyle = accent;
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.moveTo(marginX, dividerY);
        ctx.lineTo(canvas.width - marginX, dividerY);
        ctx.stroke();

        // ==========================================
        // سطر التوجيه (من قسم / إلى قسم / الموظف المختص)
        // ==========================================
        const originLabel = (cfg.originDepartmentName || '').trim()
            || ((cfg.originDepartmentId || '').trim() ? `قسم #${String(cfg.originDepartmentId).trim()}` : '');
        const deptLabel = (cfg.departmentName || '').trim()
            || ((cfg.departmentId || '').trim() ? `قسم #${String(cfg.departmentId).trim()}` : '');
        const empLabel = (cfg.employeeName || '').trim()
            || ((cfg.employeeCode || '').trim() ? `موظف #${String(cfg.employeeCode).trim()}` : '');

        const routingLine = [
            originLabel ? `من : ${originLabel}` : '',
            deptLabel ? `إلى : ${deptLabel}` : '',
            empLabel ? `الموظف المختص: ${empLabel}` : ''
        ].filter(Boolean).join('\n');

        let contentY = dividerY + 18;
        if (routingLine) {
            ctx.fillStyle = '#334155';
            contentY = drawWrappedRtl(routingLine, canvas.width - marginX, contentY, innerWidth, 26, 2, 'bold 15px Tahoma, Arial, sans-serif');
            contentY += 10;
        }

        // ==========================================
        // المحتوى
        // ==========================================
        const footerTop = canvas.height - 190;
        const signSectionTop = footerTop - 155;

        ctx.fillStyle = '#1e293b';
        const contentText = buildContentWithTopic(cfg);
        const maxBodyLines = Math.max(5, Math.floor((signSectionTop - contentY - 16) / 32));
        drawWrappedRtl(contentText, canvas.width - marginX, contentY, innerWidth, 32, maxBodyLines, '19px Tahoma, Arial, sans-serif');

        // ==========================================
        // منطقة التوقيع (يسار) + QR Code (يمين) فوق الفوتر
        // ==========================================
        ctx.strokeStyle = '#cbd5e1';
        ctx.lineWidth = 1.2;
        ctx.beginPath();
        ctx.moveTo(marginX, signSectionTop);
        ctx.lineTo(canvas.width - marginX, signSectionTop);
        ctx.stroke();

        ctx.fillStyle = '#64748b';
        ctx.font = '15px Tahoma, Arial, sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'top';
        ctx.fillText('التوقيع / الاعتماد الرسمي', marginX + 145, signSectionTop + 10);

        ctx.strokeStyle = '#94a3b8';
        ctx.setLineDash([5, 4]);
        ctx.strokeRect(marginX + 15, signSectionTop + 34, 260, 96);
        ctx.setLineDash([]);

        const configEl = document.getElementById('correspondenceDetailsConfig');
        const verifyToken = (cfg.verifyToken || configEl?.dataset.verifyToken || config?.verifyToken || '').trim();
        const verifyBase = cfg.correspondenceId
            ? `${window.location.origin}/Correspondence/Verify/${cfg.correspondenceId}`
            : '';
        const verifyUrl = verifyBase
            ? (verifyToken ? `${verifyBase}?token=${encodeURIComponent(verifyToken)}` : verifyBase)
            : '';
        const qrPayload = verifyUrl || verifyBase || `ID:${cfg.correspondenceId}|REF:${refCode}|${cfg.createdAt || ''}`;


        const qrSize = 104;
        const qrX = canvas.width - marginX - qrSize - 16;
        const qrY = signSectionTop + 16;

        const existingQrCanvas = document.getElementById('correspondenceQrCanvas');
        if (existingQrCanvas && existingQrCanvas.width > 0) {
            ctx.drawImage(existingQrCanvas, qrX, qrY, qrSize, qrSize);
        } else if (typeof buildQrMatrix === 'function') {
            const tempQr = document.createElement('canvas');
            const matrix = buildQrMatrix(qrPayload);
            const modules = matrix.length;
            const quietZone = 2;
            const size = 150;
            const cellSize = size / (modules + quietZone * 2);
            const qCtx = tempQr.getContext('2d');
            tempQr.width = size;
            tempQr.height = size;
            if (qCtx) {
                qCtx.fillStyle = '#ffffff';
                qCtx.fillRect(0, 0, size, size);
                qCtx.fillStyle = '#0f172a';
                for (let r = 0; r < modules; r++) {
                    for (let c = 0; c < modules; c++) {
                        if (matrix[r][c]) {
                            qCtx.fillRect(
                                Math.round((c + quietZone) * cellSize),
                                Math.round((r + quietZone) * cellSize),
                                Math.ceil(cellSize),
                                Math.ceil(cellSize)
                            );
                        }
                    }
                }
                ctx.drawImage(tempQr, qrX, qrY, qrSize, qrSize);
            }
        }

        ctx.fillStyle = '#0f172a';
        ctx.font = 'bold 12px Tahoma, Arial, sans-serif';
        ctx.textAlign = 'center';
        ctx.fillText(refCode, qrX + qrSize / 2, qrY + qrSize + 4);

        // ==========================================
        // Footer رسمي (4 أعمدة + Website)
        // ==========================================
        ctx.strokeStyle = '#94a3b8';
        ctx.lineWidth = 1.2;
        ctx.beginPath();
        ctx.moveTo(marginX, footerTop);
        ctx.lineTo(canvas.width - marginX, footerTop);
        ctx.stroke();

        const colGap = 12;
        const colW = (innerWidth - colGap * 3) / 4;
        const colsY = footerTop + 10;

        ctx.fillStyle = '#334155';
        drawWrappedRtl(
            'المقر الرئيسي:\nص.ب. 2692 بريد الحرية - مصر الجديدة\nالقاهرة - جمهورية مصر العربية\nهاتف: 22580006 (202+)\nEmail: arado@arado.org',
            canvas.width - marginX,
            colsY,
            colW,
            15,
            6,
            '11px Tahoma, Arial, sans-serif'
        );

        drawWrappedRtl(
            'المقر الإقليمي:\nقناة القصباء المائية - بحيرة خالد\nالشارقة - الإمارات العربية المتحدة\nهاتف: 5563399 (9716+)\nEmail: aradosh@arado.org',
            canvas.width - marginX - (colW + colGap),
            colsY,
            colW,
            15,
            6,
            '11px Tahoma, Arial, sans-serif'
        );

        ctx.save();
        ctx.fillStyle = '#334155';
        ctx.font = '11px Arial, sans-serif';
        ctx.direction = 'ltr';
        ctx.textAlign = 'left';
        ctx.textBaseline = 'top';

        const regLines = [
            'Regional Office:',
            'Qasbah Canal - Khaled Lagoon,',
            'Sharjah - United Arab Emirates.',
            'Tel: (+9716) 5563399',
            'Email: aradosh@arado.org'
        ];
        regLines.forEach((ln, i) => ctx.fillText(ln, marginX + colW + colGap, colsY + i * 15));

        const hoLines = [
            'Head Office:',
            'P.O.Box: 2692 Alhorria, Heliopolis,',
            'Cairo, Egypt.',
            'Tel: (+202) 22580006',
            'Email: arado@arado.org'
        ];
        hoLines.forEach((ln, i) => ctx.fillText(ln, marginX, colsY + i * 15));

        ctx.font = 'bold 12px Arial, sans-serif';
        ctx.textAlign = 'center';
        ctx.fillText('Website: www.arado.org', canvas.width / 2, canvas.height - 44);
        ctx.restore();

        ctx.restore();
    }



    function getSignatureSourceDataUrl() {
        const savedSelect = document.getElementById('savedSignaturesSelect');
        const sigCanvas = document.getElementById('signatureCanvas');
        const hiddenInput = document.getElementById('signatureDataUrl');

        const selectedUrl = savedSelect?.value?.trim() || selectedSavedSignatureUrl?.trim() || '';
        if (selectedUrl) {
            return Promise.resolve(selectedUrl);
        }

        const hiddenVal = hiddenInput?.value?.trim() || '';
        if (hiddenVal && hiddenVal.startsWith('data:image/')) {
            return Promise.resolve(hiddenVal);
        }

        if (!sigCanvas || sigCanvas.width === 0 || sigCanvas.height === 0) {
            return Promise.resolve(null);
        }

        return Promise.resolve(sigCanvas.toDataURL('image/png'));
    }


    function drawImageOntoCanvas(targetCanvas, imgSrc, rect) {
        return new Promise((resolve, reject) => {
            const ctx = targetCanvas.getContext('2d');
            if (!ctx) return reject(new Error('No 2D context'));

            const img = new Image();
            img.crossOrigin = 'anonymous';
            img.onload = () => {
                ctx.save();
                // Keep aspect ratio inside rect
                const scale = Math.min(rect.w / img.width, rect.h / img.height);
                const drawW = img.width * scale;
                const drawH = img.height * scale;
                const drawX = rect.x + (rect.w - drawW) / 2;
                const drawY = rect.y + (rect.h - drawH) / 2;

                ctx.drawImage(img, drawX, drawY, drawW, drawH);
                ctx.restore();
                resolve();
            };
            img.onerror = reject;
            img.src = imgSrc;
        });
    }

    const docSignState = {
        canvas: document.getElementById('docSignCanvas'),
        baseCanvas: document.createElement('canvas'),
        sigImg: null,
        x: 80,
        y: 960,
        w: 240,
        h: 90,
        scale: 1,
        dragging: false,
        dragOffsetX: 0,
        dragOffsetY: 0,
        locked: true
    };

    function captureDocBaseSnapshot() {
        const canvas = document.getElementById('docSignCanvas') || docSignState.canvas;
        if (!canvas || canvas.width < 50 || canvas.height < 50) return;

        docSignState.canvas = canvas;
        docSignState.baseCanvas.width = canvas.width;
        docSignState.baseCanvas.height = canvas.height;

        const bCtx = docSignState.baseCanvas.getContext('2d');
        if (!bCtx) return;
        bCtx.clearRect(0, 0, docSignState.baseCanvas.width, docSignState.baseCanvas.height);
        bCtx.drawImage(canvas, 0, 0);
    }

    function renderDocWithOverlay() {
        const canvas = document.getElementById('docSignCanvas') || docSignState.canvas;
        const { baseCanvas, sigImg, x, y, w, h, scale, locked } = docSignState;
        if (!canvas || !canvas.width || !canvas.height) return;

        const ctx = canvas.getContext('2d');
        if (!ctx) return;

        if (!baseCanvas.width || !baseCanvas.height) {
            captureDocBaseSnapshot();
        }

        ctx.save();
        ctx.setTransform(1, 0, 0, 1, 0, 0);
        ctx.clearRect(0, 0, canvas.width, canvas.height);

        if (baseCanvas.width && baseCanvas.height) {
            ctx.drawImage(baseCanvas, 0, 0, canvas.width, canvas.height);
        }

        if (sigImg) {
            const drawW = w * scale;
            const drawH = h * scale;
            ctx.drawImage(sigImg, x, y, drawW, drawH);

            if (!locked) {
                ctx.strokeStyle = '#0d6efd';
                ctx.lineWidth = 2;
                ctx.setLineDash([6, 4]);
                ctx.strokeRect(x, y, drawW, drawH);
            }
        }
        ctx.restore();
    }

    function getCanvasCoords(e, canvas) {
        const rect = canvas.getBoundingClientRect();
        const scaleX = canvas.width / rect.width;
        const scaleY = canvas.height / rect.height;
        return {
            px: (e.clientX - rect.left) * scaleX,
            py: (e.clientY - rect.top) * scaleY
        };
    }

    function activateSignatureOverlay(dataUrl) {
        const img = new Image();
        img.onload = () => {
            const { canvas } = docSignState;
            const targetW = Math.min(260, canvas.width * 0.32);
            const ratio = img.naturalHeight / (img.naturalWidth || 1);

            docSignState.sigImg = img;
            docSignState.w = targetW;
            docSignState.h = Math.max(50, targetW * ratio);
            docSignState.scale = 1;
            docSignState.x = Math.round(canvas.width * 0.08);
            docSignState.y = Math.round(canvas.height * 0.78);
            docSignState.locked = false;

            const range = document.getElementById('sigScaleRange');
            if (range) range.value = '1';

            renderDocWithOverlay();
        };
        img.src = dataUrl;
    }



    function pasteSignatureIntoOverlay(sigDataUrl, statusEl, successMessage) {
        const docCanvas = document.getElementById('docSignCanvas');
        if (!docCanvas || !docCanvas.width || !docCanvas.height) {
            if (statusEl) {
                statusEl.className = 'small text-danger';
                statusEl.textContent = (typeof i18n !== 'undefined' && i18n.docNotLoaded)
                    ? i18n.docNotLoaded
                    : 'Document is not loaded yet.';
            }
            return;
        }

        docSignState.canvas = docCanvas;

        if (
            docSignState.sigImg &&
            docSignState.baseCanvas.width === docCanvas.width &&
            docSignState.baseCanvas.height === docCanvas.height
        ) {
            docSignState.locked = true;
            renderDocWithOverlay();
            captureDocBaseSnapshot();
            docSignState.sigImg = null;
        } else if (
            docSignState.baseCanvas.width !== docCanvas.width ||
            docSignState.baseCanvas.height !== docCanvas.height
        ) {
            captureDocBaseSnapshot();
        }

        activateSignatureOverlay(sigDataUrl);
        if (statusEl && successMessage) {
            statusEl.className = 'small text-info';
            statusEl.textContent = successMessage;
        }
    }

    document.getElementById('btnPasteSignatureToDoc')?.addEventListener('click', async () => {
        const docCanvas = document.getElementById('docSignCanvas');
        const statusEl = document.getElementById('docSignStatus');
        if (!docCanvas || !docCanvas.width || !docCanvas.height) {
            if (statusEl) {
                statusEl.className = 'small text-danger';
                statusEl.textContent = i18n?.docNotLoaded || 'المستند لم يُحمّل بعد.';
            }
            return;
        }

        const sigDataUrl = await getSignatureSourceDataUrl();
        if (!sigDataUrl) {
            if (statusEl) {
                statusEl.className = 'small text-danger';
                statusEl.textContent = 'No signature found to paste.';
            }
            return;
        }

        docSignState.canvas = docCanvas;

        if (
            docSignState.sigImg &&
            docSignState.baseCanvas.width === docCanvas.width &&
            docSignState.baseCanvas.height === docCanvas.height
        ) {
            docSignState.locked = true;
            renderDocWithOverlay();
            captureDocBaseSnapshot();
            docSignState.sigImg = null;
        } else if (
            docSignState.baseCanvas.width !== docCanvas.width ||
            docSignState.baseCanvas.height !== docCanvas.height
        ) {
            captureDocBaseSnapshot();
        }

        const probeImg = new Image();
        try {
            const parsed = new URL(sigDataUrl, window.location.origin);
            if (parsed.origin !== window.location.origin) {
                probeImg.crossOrigin = 'anonymous';
            }
        } catch {
            // data: URL أو مسار نسبي
        }

        probeImg.onload = () => {
            activateSignatureOverlay(sigDataUrl);
            if (statusEl) {
                statusEl.className = 'small text-info';
                statusEl.textContent = 'Signature pasted. Drag, use arrows, or resize, then Lock/Save.';
            }
        };

        probeImg.onerror = () => {
            if (statusEl) {
                statusEl.className = 'small text-danger';
                statusEl.textContent = 'Could not load signature image (check URL/auth/CORS).';
            }
        };

        probeImg.src = sigDataUrl;
    });




    document.addEventListener('paste', (e) => {
        const docCanvas = document.getElementById('docSignCanvas');
        if (!docCanvas || !e.clipboardData) return;

        const imgItem = [...e.clipboardData.items].find(i => i.type.startsWith('image/'));
        if (!imgItem) return;

        const blob = imgItem.getAsFile();
        if (!blob) return;

        const reader = new FileReader();
        reader.onload = () => {
            docSignState.canvas = docCanvas;
            if (docSignState.sigImg) {
                docSignState.locked = true;
                renderDocWithOverlay();
                captureDocBaseSnapshot();
                docSignState.sigImg = null;
            } else if (!docSignState.baseCanvas.width || !docSignState.baseCanvas.height) {
                captureDocBaseSnapshot();
            }
            activateSignatureOverlay(reader.result);
        };
        reader.readAsDataURL(blob);
    });






 




    function initSignatureDragControls() {
        const canvas = document.getElementById('docSignCanvas') || docSignState.canvas;
        if (!canvas) return;
        docSignState.canvas = canvas;

        if (canvas.dataset.dragBound !== '1') {
            canvas.dataset.dragBound = '1';

            canvas.addEventListener('pointerdown', (e) => {
                if (docSignState.locked || !docSignState.sigImg) return;
                const { px, py } = getCanvasCoords(e, canvas);
                const drawW = docSignState.w * docSignState.scale;
                const drawH = docSignState.h * docSignState.scale;

                if (px >= docSignState.x && px <= docSignState.x + drawW &&
                    py >= docSignState.y && py <= docSignState.y + drawH) {
                    docSignState.dragging = true;
                    docSignState.dragOffsetX = px - docSignState.x;
                    docSignState.dragOffsetY = py - docSignState.y;
                    canvas.setPointerCapture(e.pointerId);
                }
            });

            canvas.addEventListener('pointermove', (e) => {
                if (!docSignState.dragging) return;
                const { px, py } = getCanvasCoords(e, canvas);
                const drawW = docSignState.w * docSignState.scale;
                const drawH = docSignState.h * docSignState.scale;
                const maxX = Math.max(0, canvas.width - drawW);
                const maxY = Math.max(0, canvas.height - drawH);

                docSignState.x = Math.max(0, Math.min(maxX, px - docSignState.dragOffsetX));
                docSignState.y = Math.max(0, Math.min(maxY, py - docSignState.dragOffsetY));
                renderDocWithOverlay();
            });

            const stopDrag = () => { docSignState.dragging = false; };
            canvas.addEventListener('pointerup', stopDrag);
            canvas.addEventListener('pointercancel', stopDrag);
        }

        const controls = document.getElementById('sigOverlayControls');
        if (controls && controls.dataset.nudgeBound !== '1') {
            controls.dataset.nudgeBound = '1';

            controls.addEventListener('click', (e) => {
                const btn = e.target.closest('[data-nudge]');
                if (!btn) return;

                e.preventDefault();
                const liveCanvas = document.getElementById('docSignCanvas');
                if (!liveCanvas) return;
                docSignState.canvas = liveCanvas;

                if (!docSignState.sigImg) {
                    const statusEl = document.getElementById('docSignStatus');
                    if (statusEl) statusEl.textContent = 'الصق التوقيع أولاً قبل التحريك.';
                    return;
                }

                docSignState.locked = false;
                const step = e.shiftKey ? 30 : 12;
                const dir = btn.dataset.nudge;

                if (dir === 'up') docSignState.y -= step;
                if (dir === 'down') docSignState.y += step;
                if (dir === 'left') docSignState.x -= step;
                if (dir === 'right') docSignState.x += step;

                const drawW = docSignState.w * docSignState.scale;
                const drawH = docSignState.h * docSignState.scale;
                docSignState.x = Math.max(-drawW * 0.5, Math.min(liveCanvas.width - drawW * 0.5, docSignState.x));
                docSignState.y = Math.max(-drawH * 0.5, Math.min(liveCanvas.height - drawH * 0.5, docSignState.y));

                renderDocWithOverlay();
            });
        }

        const scaleRange = document.getElementById('sigScaleRange');
        if (scaleRange && scaleRange.dataset.bound !== '1') {
            scaleRange.dataset.bound = '1';
            scaleRange.addEventListener('input', (e) => {
                docSignState.scale = parseFloat(e.target.value) || 1;
                docSignState.locked = false;
                renderDocWithOverlay();
            });
        }

        const flattenBtn = document.getElementById('btnFlattenSignature');
        if (flattenBtn && flattenBtn.dataset.bound !== '1') {
            flattenBtn.dataset.bound = '1';
            flattenBtn.addEventListener('click', () => {
                docSignState.locked = true;
                renderDocWithOverlay();
                captureDocBaseSnapshot();
                docSignState.sigImg = null;
            });
        }
    }


  
    function initCreateMemoLivePreview(isRtl) {
        const subjectAr = document.getElementById('SubjectAr');
        const subjectEn = document.getElementById('SubjectEn');
        const subjectFr = document.getElementById('SubjectFr');
        const langSelect = document.getElementById('Language');
        const summaryEl = document.getElementById('Summary');
        const bodyEl = document.getElementById('BodyHtml');
        const originDept = document.getElementById('originDeptSelect');
        const deptSelect = document.getElementById('deptSelect');
        const empSelect = document.getElementById('empSelect');
        const classificationEl = document.getElementById('Classification');
        const priorityEl = document.getElementById('Priority');
        const caveatsEl = document.getElementById('HandlingCaveats');
        const filesInput = document.getElementById('internalFiles');

        // حقول الختم واللون من _DocumentTemplatePicker
        const stampInput = document.getElementById('StampText');
        const stampColorInput = document.getElementById('StampColorHex');

        const previewDate = document.getElementById('liveMemoDate');
        const previewSubject = document.getElementById('liveMemoSubject');
        const previewSummaryBox = document.getElementById('liveMemoSummaryBox');
        const previewSummary = document.getElementById('liveMemoSummary');
        const previewBody = document.getElementById('liveMemoBody');
        const previewRouting = document.getElementById('liveMemoRouting');
        const previewClass = document.getElementById('liveMemoClassification');
        const previewPriority = document.getElementById('liveMemoPriority');
        const previewCaveats = document.getElementById('liveMemoCaveats');
        const previewFiles = document.getElementById('liveMemoFilesCount');
        const previewStampBadge = document.getElementById('liveMemoStampBadge');
        const previewWatermark = document.getElementById('liveMemoWatermark');

        if (!previewSubject || !previewBody) return;

        if (previewDate && !previewDate.textContent.trim()) {
            previewDate.textContent = new Date().toLocaleDateString(isRtl ? 'ar-EG' : 'en-GB', {
                day: 'numeric',
                month: 'long',
                year: 'numeric'
            });
        }

        function getSelectedTexts(selectEl) {
            if (!selectEl) return [];
            if (selectEl.tomselect) {
                const vals = selectEl.tomselect.getValue();
                const arr = Array.isArray(vals) ? vals : (vals ? [vals] : []);
                return arr.map(v => selectEl.tomselect.options[v]?.text || v).filter(Boolean);
            }
            return Array.from(selectEl.selectedOptions || []).map(o => o.textContent.trim()).filter(Boolean);
        }

        function getSingleSelectedText(selectEl) {
            if (!selectEl) return '';
            if (selectEl.tomselect) {
                const val = selectEl.tomselect.getValue();
                const key = Array.isArray(val) ? val[0] : val;
                return key ? (selectEl.tomselect.options[key]?.text || '') : '';
            }
            const opt = selectEl.selectedOptions?.[0];
            return opt?.value ? opt.textContent.trim() : '';
        }

        function stripHtmlToText(html) {
            const div = document.createElement('div');
            div.innerHTML = html || '';
            return (div.textContent || div.innerText || '').trim();
        }

        function renderLivePreview() {
            const activeLang = (langSelect?.value || (isRtl ? 'ar' : 'en')).toLowerCase();
            const subj = (
                (activeLang === 'en' ? subjectEn?.value : activeLang === 'fr' ? subjectFr?.value : subjectAr?.value)
                || subjectAr?.value
                || subjectEn?.value
                || subjectFr?.value
                || ''
            ).trim();

            previewSubject.textContent = subj || (isRtl ? '(الموضوع قيد الكتابة...)' : '(Subject pending...)');

            const summaryVal = (summaryEl?.value || '').trim();
            if (previewSummaryBox && previewSummary) {
                previewSummary.textContent = summaryVal;
                previewSummaryBox.classList.toggle('d-none', !summaryVal);
            }

            const rawBody = bodyEl?.value || '';
            const cleanBody = rawBody.includes('<') ? stripHtmlToText(rawBody) : rawBody.trim();
            if (cleanBody) {
                previewBody.textContent = cleanBody;
            } else {
                previewBody.innerHTML = `<span class="fst-italic text-muted">${isRtl
                    ? 'سيظهر نص المذكرة هنا مباشرة وبشكل متناسق مع الترويسة والأختام أثناء كتابتك...'
                    : 'Memo body will appear here live as you type...'
                    }</span>`;
            }

            const fromText = getSingleSelectedText(originDept);
            const targetDepts = getSelectedTexts(deptSelect);
            const targetEmps = getSelectedTexts(empSelect);

            const routingParts = [];
            if (fromText) routingParts.push(`${isRtl ? 'من' : 'From'}: ${fromText}`);
            if (targetDepts.length) routingParts.push(`${isRtl ? 'إلى إدارات' : 'Depts'}: ${targetDepts.join('، ')}`);
            if (targetEmps.length) routingParts.push(`${isRtl ? 'موظفون' : 'Staff'}: ${targetEmps.join('، ')}`);

            if (previewRouting) {
                previewRouting.textContent = routingParts.join('  |  ');
            }

            if (previewClass && classificationEl) {
                previewClass.textContent = getSingleSelectedText(classificationEl);
            }
            if (previewPriority && priorityEl) {
                previewPriority.textContent = getSingleSelectedText(priorityEl);
            }

            const stampVal = (stampInput?.value || '').trim();
            const stampColor = (stampColorInput?.value || '#155b4b').trim();
            if (previewStampBadge) {
                previewStampBadge.textContent = stampVal;
                previewStampBadge.style.backgroundColor = stampColor;
                previewStampBadge.classList.toggle('d-none', !stampVal);
            }
            if (previewWatermark) {
                previewWatermark.textContent = stampVal || (isRtl ? 'مسودة غير مصدرة' : 'DRAFT');
                previewWatermark.style.color = stampVal ? stampColor : '';
            }

            if (previewCaveats) {
                const cav = (caveatsEl?.value || '').trim();
                previewCaveats.textContent = cav ? `${isRtl ? 'تداول' : 'Handling'}: ${cav}` : '';
            }
            if (previewFiles) {
                const count = filesInput?.files?.length || 0;
                previewFiles.textContent = count > 0
                    ? (isRtl ? `المرفقات: ${count}` : `Attachments: ${count}`)
                    : '';
            }
        }

        const inputs = [
            subjectAr, subjectEn, subjectFr, langSelect,
            summaryEl, bodyEl, originDept, deptSelect,
            empSelect, classificationEl, priorityEl, caveatsEl,
            filesInput, stampInput, stampColorInput
        ];

        const boundTomSelects = new Set();
        function bindTomSelectListeners() {
            [langSelect, originDept, deptSelect, empSelect, classificationEl, priorityEl].forEach(el => {
                if (el?.tomselect && !boundTomSelects.has(el.tomselect)) {
                    boundTomSelects.add(el.tomselect);
                    el.tomselect.on('change', renderLivePreview);
                }
            });
        }

        inputs.forEach(el => {
            el?.addEventListener('input', renderLivePreview);
            el?.addEventListener('change', renderLivePreview);
        });

        bindTomSelectListeners();
        setTimeout(bindTomSelectListeners, 150);

        document.addEventListener('arado:templateChanged', () => {
            requestAnimationFrame(renderLivePreview);
        });

        if (bodyEl) {
            const observer = new MutationObserver(renderLivePreview);
            observer.observe(bodyEl, { attributes: true, attributeFilter: ['value'] });
        }

        renderLivePreview();
    }

    window.initCreateMemoLivePreview = initCreateMemoLivePreview;


    let activeSignatureColor = rootEl?.dataset.signatureColor || '#0c1f3a';

    function getSignatureInkColor() {
        const picker = document.getElementById('signatureColorPicker');
        const val = (picker?.value || activeSignatureColor || '#0c1f3a').trim();
        return /^#[0-9a-fA-F]{6}$/.test(val) ? val : '#0c1f3a';
    }

    function initSignatureColorControls() {
        const picker = document.getElementById('signatureColorPicker');
        const sigCanvas = document.getElementById('signatureCanvas');
        const sigCtx = sigCanvas?.getContext('2d');
        const docCanvas = document.getElementById('docSignCanvas');
        const docCtx = docCanvas?.getContext('2d');

        function applyColor(nextColor) {
            if (!/^#[0-9a-fA-F]{6}$/.test(nextColor)) return;
            activeSignatureColor = nextColor;
            if (picker && picker.value.toLowerCase() !== nextColor.toLowerCase()) {
                picker.value = nextColor;
            }
            if (sigCtx) {
                sigCtx.strokeStyle = nextColor;
                sigCtx.fillStyle = nextColor;
            }
            if (docCtx) {
                docCtx.strokeStyle = nextColor;
                docCtx.fillStyle = nextColor;
            }
        }

        picker?.addEventListener('input', (e) => applyColor(e.target.value));
        picker?.addEventListener('change', (e) => applyColor(e.target.value));

        document.querySelectorAll('[data-sig-color]').forEach((btn) => {
            btn.addEventListener('click', () => applyColor(btn.dataset.sigColor || '#0c1f3a'));
        });

        applyColor(getSignatureInkColor());
    }


    function boot() {
        if (typeof window.initSearchableDropdowns === 'function') {
            window.initSearchableDropdowns(document);
        }
        //initStandaloneSignaturePad();
        //initCreateBarcodeModule();

        //initDocSignModule();
        //initBarcodeModule();
        //initTrackingCodesModule();
        //initAllCameraAttachmentCaptures(document);
        // داخل boot() في correspondence-details.js
        const docDir = (document.documentElement?.dir || '').toLowerCase();
        const isRtlLang = docDir ? docDir === 'rtl' : (config.lang || 'ar').toLowerCase() === 'ar';
        initCreateMemoLivePreview(isRtlLang);

        const canViewContent = rootEl?.dataset.canViewContent === 'true';

        const isReadOnlyCc = rootEl?.dataset.readonlyCc === 'true' || config.isReadOnlyCc;
        initRouteActionValidation();
        initTrackingCodesModule()
        initCreateBarcodeModule()
        initAllCameraAttachmentCaptures(document)
        if (canViewContent &&  !isReadOnlyCc) {
            initSignatureColorControls();
            initDocSignModule()
            loadSavedSignaturesIntoSelect();
            initStandaloneSignaturePad()
            initSignatureDragControls();
        }


    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
})();