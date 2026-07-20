// ==UserScript==
// @name         TradingView VWAP Export Hub (Stable Fix)
// @match        https://*.tradingview.com/chart/*
// @connect      127.0.0.1
// @grant        GM_xmlhttpRequest
// ==/UserScript==

(function () {
    'use strict';

    // =====================================================================
    // TradingView → cTrader VWAP Data Bridge
    // ---------------------------------------------------------------------
    // This userscript reads the numerical values displayed by the
    // "VWAP Export Hub (GER40 + EURUSD)" Pine indicator in TradingView.
    //
    // Every 250 milliseconds it:
    //   1. Finds TradingView's indicator legend.
    //   2. Isolates the text belonging to the VWAP Export Hub indicator.
    //   3. Extracts the first ten decimal numbers from that text.
    //   4. Maps those numbers to GER40 and EURUSD VWAP-band values.
    //   5. Packages the values as JSON.
    //   6. Sends the JSON to a local cTrader listener on port 8081.
    //
    // GM_xmlhttpRequest is used instead of the browser's normal fetch()
    // because Tampermonkey can send the request from its extension context.
    // The @connect and @grant entries above give the script permission to
    // communicate with the local HTTP server running at 127.0.0.1.
    // =====================================================================

    const LOCAL_SERVER_PORT = 8081;
    const DATA_REFRESH_INTERVAL_MS = 250;
    const CONNECTION_CHECK_INTERVAL_MS = 1000;
    const CONNECTION_TIMEOUT_MS = 2000;

    const INDICATOR_NAME_MARKER = 'VWAP Export Hub (GER40 + EURUSD)';
    const TRADINGVIEW_LEGEND_SELECTOR = '[data-qa-id="legend-sources-wrapper"]';

    const CONNECTED_BORDER_COLOR = '#00ff00';
    const DISCONNECTED_BORDER_COLOR = 'red';

    // ---------------------------------------------------------------------
    // Create the small status panel displayed over the TradingView chart.
    //
    // This panel is only for visibility and debugging. It lets us confirm
    // that values are being found and whether cTrader is responding.
    // ---------------------------------------------------------------------
    const statusPanel = document.createElement('div');

    statusPanel.style = `
        position: fixed;
        top: 60px;
        right: 20px;
        background: rgba(0,0,0,0.9);
        color: #00ff00;
        padding: 12px;
        font-family: monospace;
        font-size: 12px;
        z-index: 99999;
        border: 1px solid #00ff00;
        min-width: 260px;
    `;

    document.body.appendChild(statusPanel);

    // This timestamp is updated whenever the local cTrader server responds
    // successfully to one of our POST requests.
    let lastSuccessfulSendTime = Date.now();

    // ---------------------------------------------------------------------
    // Connection-status indicator
    //
    // A green border means cTrader has responded within the last two seconds.
    // A red border means no successful response has been received recently.
    // ---------------------------------------------------------------------
    setInterval(() => {
        const millisecondsSinceLastSuccess = Date.now() - lastSuccessfulSendTime;
        const connectionIsRecent = millisecondsSinceLastSuccess <= CONNECTION_TIMEOUT_MS;

        statusPanel.style.borderColor = connectionIsRecent
            ? CONNECTED_BORDER_COLOR
            : DISCONNECTED_BORDER_COLOR;
    }, CONNECTION_CHECK_INTERVAL_MS);

    // ---------------------------------------------------------------------
    // Extract decimal numbers from TradingView's legend text.
    //
    // Examples matched by this expression:
    //   24,852.54
    //   1.08342
    //
    // The function returns an array of matching strings, or null when no
    // matching values are present.
    // ---------------------------------------------------------------------
    function extractDecimalNumbers(text) {
        return text.match(/\d{1,3}(?:,\d{3})*\.\d+|\d+\.\d+/g);
    }

    // ---------------------------------------------------------------------
    // Main export loop
    // ---------------------------------------------------------------------
    setInterval(() => {
        // TradingView places the visible indicator names and values inside
        // this legend container. If it is not available yet, there is simply
        // nothing to read during this iteration.
        const legendContainer = document.querySelector(TRADINGVIEW_LEGEND_SELECTOR);
        if (!legendContainer) return;

        const completeLegendText = legendContainer.innerText;

        // Isolate the portion of the legend that appears after our Pine
        // indicator's name. This prevents unrelated numbers elsewhere in the
        // TradingView legend from being mapped as VWAP data.
        const legendSections = completeLegendText.split(INDICATOR_NAME_MARKER);
        if (legendSections.length < 2) return;

        const exportHubText = legendSections[1];

        // The Pine script plots ten values in this exact order:
        //
        // GER40:  VWAP, TOP1, BOT1, TOP2, BOT2
        // EURUSD: VWAP, TOP1, BOT1, TOP2, BOT2
        //
        // This script depends on that order remaining unchanged.
        const extractedValueStrings = extractDecimalNumbers(exportHubText);

        if (!extractedValueStrings || extractedValueStrings.length < 10) {
            const numberOfValuesFound = extractedValueStrings
                ? extractedValueStrings.length
                : 0;

            statusPanel.innerHTML = `
                <b>VWAP HUB</b><br><br>
                Waiting for data...<br>
                Found: ${numberOfValuesFound}
            `;

            return;
        }

        // Remove thousands separators before converting each extracted string
        // into an actual JavaScript number.
        const extractedNumbers = extractedValueStrings.map(valueString =>
            parseFloat(valueString.replace(/,/g, ''))
        );

        // Map the first five numbers to GER40 according to the Pine plot order.
        const ger40Data = {
            VWAP: extractedNumbers[0],
            TOP1: extractedNumbers[1],
            BOT1: extractedNumbers[2],
            TOP2: extractedNumbers[3],
            BOT2: extractedNumbers[4]
        };

        // Map the next five numbers to EURUSD according to the Pine plot order.
        const eurUsdData = {
            VWAP: extractedNumbers[5],
            TOP1: extractedNumbers[6],
            BOT1: extractedNumbers[7],
            TOP2: extractedNumbers[8],
            BOT2: extractedNumbers[9]
        };

        // This object becomes the JSON message received by cTrader.
        // The capitalized property names are intentionally preserved because
        // the receiving C# code expects this exact JSON structure.
        const exportPayload = {
            GER40: ger40Data,
            EURUSD: eurUsdData
        };

        // Show a small sample of the extracted values. Displaying every value
        // would make the box unnecessarily large; these are enough to verify
        // that both instruments are being read correctly.
        statusPanel.innerHTML = `
            <b>VWAP EXPORT HUB</b><br><br>

            GER VWAP: ${ger40Data.VWAP}<br>
            GER TOP1: ${ger40Data.TOP1}<br><br>

            EUR VWAP: ${eurUsdData.VWAP}<br>
            EUR TOP1: ${eurUsdData.TOP1}<br><br>

            Status: ACTIVE
        `;

        // Send the complete payload to the local HTTP listener hosted by
        // cTrader. JSON.stringify() converts the JavaScript object into the
        // text-based JSON format that the C# receiver can parse.
        GM_xmlhttpRequest({
            method: 'POST',
            url: `http://127.0.0.1:${LOCAL_SERVER_PORT}/`,
            data: JSON.stringify(exportPayload),
            headers: {
                'Content-Type': 'application/json'
            },
            onload: () => {
                // Any HTTP response confirms that the local server received
                // and answered the request, so the connection is considered
                // alive at this moment.
                lastSuccessfulSendTime = Date.now();
            },
            onerror: () => {
                // Keep the latest values visible while adding an immediate
                // warning that the local request failed.
                statusPanel.innerHTML += '<br><span style="color:red;">OFFLINE</span>';
            }
        });
    }, DATA_REFRESH_INTERVAL_MS);
})();
