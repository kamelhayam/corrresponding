/* =========================================
   ARADO Official Preview & Stamp Badge
   ========================================= */
#aradoOfficialPreview {
    background: #ffffff;
    border - radius: 10px;
}

#aradoOfficialPreview.badge.text - truncate {
    max - width: 240px;
    display: inline - block;
    vertical - align: middle;
}

/* =========================================
   Signature & Document Sign Canvases
   ========================================= */
#signatureCanvas,
    #docSignCanvas {
    display: block;
    max - width: 100 %;
    background - color: #ffffff;
    touch - action: none;
    cursor: crosshair;
}

#signedDocPreviewImg {
    max - height: 260px;
    object - fit: contain;
    background - color: #ffffff;
}

/* =========================================
   Collapse Minimize / Maximize Icons
   ========================================= */
.minimize - btn[aria - expanded="true"] .icon - closed,
.minimize - btn[aria - expanded="false"] .icon - open {
    display: none;
}

/* =========================================
   Print Image Only (Fallback for window.print)
   ========================================= */
@media print {
    body.print - image - only > *: not(#printOnlyCorrespondenceImg) {
        display: none!important;
    }

    body.print - image - only * {
        visibility: hidden!important;
    }

    body.print - image - only #printOnlyCorrespondenceImg,
        body.print - image - only #printOnlyCorrespondenceImg * {
            visibility: visible!important;
        }

    body.print - image - only #printOnlyCorrespondenceImg {
        position: fixed;
        inset: 0;
        width: 100 %;
        height: 100 %;
        max - width: 100 %;
        max - height: 100 %;
        object - fit: contain;
        background: #ffffff;
        margin: 0;
        padding: 8mm;
        z - index: 99999;
    }
}