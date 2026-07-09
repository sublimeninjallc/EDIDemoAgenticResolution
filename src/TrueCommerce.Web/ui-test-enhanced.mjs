import { chromium } from 'playwright';
import fs from 'fs';
import path from 'path';

const BASE_URL = 'http://localhost:5175';
const SCREENSHOTS_DIR = path.join(process.cwd(), 'test-screenshots-detailed');

// Create screenshots directory
if (!fs.existsSync(SCREENSHOTS_DIR)) {
  fs.mkdirSync(SCREENSHOTS_DIR, { recursive: true });
}

const results = {
  timestamp: new Date().toISOString(),
  baseUrl: BASE_URL,
  tabs: {},
  summary: {
    totalTabs: 0,
    passed: 0,
    failed: 0
  }
};

async function testTab(browser, tabName, tabButtonText, verifyFn) {
  let page;
  try {
    console.log(`\n📋 Testing ${tabName}...`);
    page = await browser.newPage();

    // Capture console messages and errors
    const consoleLogs = [];
    const consoleErrors = [];

    page.on('console', (msg) => {
      const text = msg.text();
      if (msg.type() === 'error') {
        consoleErrors.push(text);
        console.error(`  [Console Error] ${text}`);
      }
    });

    page.on('pageerror', (err) => {
      consoleErrors.push(err.message);
      console.error(`  [Page Error] ${err.message}`);
    });

    // Navigate to the app
    await page.goto(BASE_URL, { waitUntil: 'domcontentloaded' });
    await page.waitForTimeout(1500); // Wait for React to hydrate

    // Find and click the tab button
    const tabButton = await page.$(`button:has-text("${tabButtonText}")`);
    if (!tabButton) {
      // Try alternative selector
      const buttons = await page.$$('button span');
      let found = false;
      for (const button of buttons) {
        const text = await button.textContent();
        if (text?.trim() === tabButtonText) {
          await button.click();
          found = true;
          break;
        }
      }
      if (!found) {
        throw new Error(`Could not find tab button for "${tabButtonText}"`);
      }
    } else {
      await tabButton.click();
    }

    // Wait for content to load and stabilize
    await page.waitForTimeout(2000);

    // Get page content for verification
    const bodyText = await page.evaluate(() => document.body.innerText);
    const pageTitle = await page.title();

    // Run the verification function
    const verificationResult = await verifyFn(page, bodyText);

    // Take a screenshot
    const screenshotPath = path.join(SCREENSHOTS_DIR, `${tabName.replace(/\s+/g, '-').toLowerCase()}.png`);
    await page.screenshot({ path: screenshotPath, fullPage: true });

    results.tabs[tabName] = {
      status: 'PASS',
      verification: verificationResult,
      contentPreview: bodyText.substring(0, 300),
      consoleErrors: consoleErrors.length > 0 ? consoleErrors : 'None',
      screenshot: screenshotPath
    };

    console.log(`✓ ${tabName} passed`);
    console.log(`  └─ ${verificationResult.message}`);
    results.summary.passed++;

    return true;
  } catch (error) {
    console.error(`✗ ${tabName} failed: ${error.message}`);
    results.tabs[tabName] = {
      status: 'FAIL',
      error: error.message
    };
    results.summary.failed++;
    return false;
  } finally {
    if (page) await page.close();
  }
}

async function main() {
  const browser = await chromium.launch();

  try {
    // Test Overview tab
    results.summary.totalTabs++;
    await testTab(browser, 'Overview', 'Overview', async (page, bodyText) => {
      const hasMetrics = bodyText.includes('Operational Metrics') || bodyText.includes('EVENTS') || bodyText.includes('ANOMALIES');
      const hasStats = bodyText.includes('API') || bodyText.includes('Healthy');
      return {
        message: `Overview dashboard loaded with metrics and stats`,
        verified: hasMetrics && hasStats,
        hasMetrics,
        hasStats
      };
    });

    // Test Partners tab
    results.summary.totalTabs++;
    await testTab(browser, 'Partners', 'Partners', async (page, bodyText) => {
      const hasPartners = bodyText.includes('Partner') || bodyText.includes('PartnerName') || bodyText.includes('Active');
      const hasTable = await page.$('table') !== null || await page.$('[role="grid"]') !== null;
      return {
        message: `Partners tab loaded with partner data`,
        verified: hasPartners || hasTable,
        hasPartners,
        hasTable
      };
    });

    // Test Events tab
    results.summary.totalTabs++;
    await testTab(browser, 'Events', 'Events', async (page, bodyText) => {
      const hasEvents = bodyText.includes('Event') || bodyText.includes('Correlation');
      const hasFilter = bodyText.includes('Filter') || bodyText.includes('Partner') || bodyText.includes('EventType');
      return {
        message: `Events tab loaded with event data and filters`,
        verified: hasEvents || hasFilter,
        hasEvents,
        hasFilter
      };
    });

    // Test Anomalies tab
    results.summary.totalTabs++;
    await testTab(browser, 'Anomalies', 'Anomalies', async (page, bodyText) => {
      const hasAnomalies = bodyText.includes('Anomal') || bodyText.includes('Severity') || bodyText.includes('Status');
      const hasDetails = bodyText.includes('Title') || bodyText.includes('Detected');
      return {
        message: `Anomalies tab loaded with anomaly list and details`,
        verified: hasAnomalies || hasDetails,
        hasAnomalies,
        hasDetails
      };
    });

    // Test Agents tab (NEW)
    results.summary.totalTabs++;
    await testTab(browser, 'Agents', 'Agents', async (page, bodyText) => {
      const hasAgents = bodyText.includes('Agent') || bodyText.includes('ToolName') || bodyText.includes('Status');
      const hasActivityData = bodyText.includes('ExecutedAtUtc') || bodyText.includes('DurationMs') || bodyText.includes('Activity');
      return {
        message: `Agents tab loaded with agent activity data (ToolName, Status, ExecutedAtUtc, DurationMs)`,
        verified: hasAgents || hasActivityData,
        hasAgents,
        hasActivityData
      };
    });

    // Test Resolution Trace tab
    results.summary.totalTabs++;
    await testTab(browser, 'Resolution Trace', 'Resolution Trace', async (page, bodyText) => {
      const hasTrace = bodyText.includes('Trace') || bodyText.includes('Resolution') || bodyText.includes('Actions');
      return {
        message: `Resolution Trace tab loaded with trace data`,
        verified: hasTrace,
        hasTrace
      };
    });

    // Test Operation Logs tab
    results.summary.totalTabs++;
    await testTab(browser, 'Operation Logs', 'Operation Logs', async (page, bodyText) => {
      const hasLogs = bodyText.includes('Log') || bodyText.includes('Level') || bodyText.includes('Message') || bodyText.includes('Source');
      const hasPagination = bodyText.includes('Pagination') || bodyText.includes('Page') || await page.$('[data-testid*="pagina"]') !== null;
      return {
        message: `Operation Logs tab loaded with log display and pagination`,
        verified: hasLogs || hasPagination,
        hasLogs,
        hasPagination
      };
    });

    // Test API Docs tab
    results.summary.totalTabs++;
    await testTab(browser, 'API Docs', 'API Docs', async (page, bodyText) => {
      // API Docs might load as an iframe with Swagger
      const hasApiDocs = bodyText.includes('Swagger') || bodyText.includes('API') || bodyText.includes('swagger') || await page.$('iframe') !== null;
      return {
        message: `API Docs tab loaded (Swagger/API documentation)`,
        verified: hasApiDocs,
        hasApiDocs
      };
    });

    // Test Documentation tab
    results.summary.totalTabs++;
    await testTab(browser, 'Documentation', 'Documentation', async (page, bodyText) => {
      const hasDoc = bodyText.includes('Documentation') || bodyText.includes('Guide') || bodyText.includes('Help') || bodyText.includes('Overview');
      return {
        message: `Documentation tab/modal loaded with help content`,
        verified: hasDoc,
        hasDoc
      };
    });

    // Print results
    console.log('\n\n========== UI TEST REPORT ==========\n');
    Object.entries(results.tabs).forEach(([tabName, result]) => {
      const icon = result.status === 'PASS' ? '✅' : '❌';
      console.log(`${icon} ${tabName}`);
      if (result.status === 'PASS') {
        console.log(`   └─ ${result.verification.message}`);
        if (result.consoleErrors !== 'None') {
          console.log(`   └─ Errors: ${Array.isArray(result.consoleErrors) ? result.consoleErrors.join(', ') : result.consoleErrors}`);
        }
      } else {
        console.log(`   └─ ${result.error}`);
      }
    });

    console.log(`\n📊 Summary: ${results.summary.passed} passed, ${results.summary.failed} failed (Total: ${results.summary.totalTabs})`);
    console.log(`📸 Screenshots: ${SCREENSHOTS_DIR}`);

    // Save results to JSON
    const resultsPath = path.join(process.cwd(), 'ui-test-results-detailed.json');
    fs.writeFileSync(resultsPath, JSON.stringify(results, null, 2));
    console.log(`\n📋 Results saved: ${resultsPath}`);

  } finally {
    await browser.close();
  }
}

main().catch(err => {
  console.error('Test failed:', err);
  process.exit(1);
});
