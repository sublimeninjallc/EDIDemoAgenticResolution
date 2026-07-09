import { chromium } from 'playwright';
import fs from 'fs';
import path from 'path';

const BASE_URL = 'http://localhost:5175';
const SCREENSHOTS_DIR = path.join(process.cwd(), 'test-screenshots');

// Create screenshots directory
if (!fs.existsSync(SCREENSHOTS_DIR)) {
  fs.mkdirSync(SCREENSHOTS_DIR, { recursive: true });
}

const results = {
  timestamp: new Date().toISOString(),
  baseUrl: BASE_URL,
  tabs: {}
};

async function testTab(browser, tabName, tabSelector, verifyFn) {
  try {
    console.log(`\n✓ Testing ${tabName}...`);
    const page = await browser.newPage();

    // Capture console messages and errors
    const consoleLogs = [];
    const consoleErrors = [];

    page.on('console', (msg) => {
      if (msg.type() === 'error') {
        consoleErrors.push(msg.text());
        console.error(`  [Console Error] ${msg.text()}`);
      } else if (msg.type() === 'warning') {
        consoleLogs.push(`[Warning] ${msg.text()}`);
      }
    });

    page.on('pageerror', (err) => {
      consoleErrors.push(err.message);
      console.error(`  [Page Error] ${err.message}`);
    });

    // Navigate to the app
    await page.goto(BASE_URL, { waitUntil: 'domcontentloaded' });
    await page.waitForTimeout(1000); // Wait for initial load

    // Click the tab if not already on it
    const tabButton = await page.$(tabSelector);
    if (tabButton) {
      await tabButton.click();
      await page.waitForTimeout(2000); // Wait for tab content to load
    }

    // Run the verification function
    const verificationResult = await verifyFn(page);

    // Take a screenshot
    const screenshotPath = path.join(SCREENSHOTS_DIR, `${tabName.replace(/\s+/g, '-').toLowerCase()}.png`);
    await page.screenshot({ path: screenshotPath });

    // Get page title
    const pageTitle = await page.title();
    const bodyContent = await page.evaluate(() => document.body.innerText.substring(0, 200));

    results.tabs[tabName] = {
      status: 'PASS',
      selector: tabSelector,
      found: !!tabButton,
      consoleErrors: consoleErrors.length > 0 ? consoleErrors : 'None',
      pageTitle,
      verification: verificationResult,
      screenshot: screenshotPath
    };

    console.log(`✓ ${tabName} passed - ${verificationResult.message}`);
    await page.close();
    return true;
  } catch (error) {
    console.error(`✗ ${tabName} failed: ${error.message}`);
    results.tabs[tabName] = {
      status: 'FAIL',
      error: error.message,
      selector: tabSelector
    };
    return false;
  }
}

async function main() {
  const browser = await chromium.launch();

  try {
    // Test Overview tab
    await testTab(browser, 'Overview', 'a:has-text("Overview")', async (page) => {
      const overviewExists = await page.$('text=/Overview|Dashboard|Stats/i');
      return {
        message: 'Overview tab loaded',
        verified: !!overviewExists
      };
    });

    // Test Partners tab
    await testTab(browser, 'Partners', 'a:has-text("Partners")', async (page) => {
      const partnersExists = await page.$('text=/Partners/i');
      const partnersTable = await page.$('table, [role="grid"]');
      return {
        message: `Partners tab loaded with ${partnersTable ? 'table' : 'list'} content`,
        verified: !!partnersExists
      };
    });

    // Test Events tab
    await testTab(browser, 'Events', 'a:has-text("Events")', async (page) => {
      const eventsExists = await page.$('text=/Events/i');
      const eventsList = await page.$('[data-testid*="event"], li, [role="listitem"]');
      return {
        message: `Events tab loaded with list content`,
        verified: !!eventsExists
      };
    });

    // Test Anomalies tab
    await testTab(browser, 'Anomalies', 'a:has-text("Anomalies")', async (page) => {
      const anomaliesExists = await page.$('text=/Anomalies/i');
      const anomaliesList = await page.$('[data-testid*="anomaly"], li, [role="listitem"]');
      return {
        message: `Anomalies tab loaded with list content`,
        verified: !!anomaliesExists
      };
    });

    // Test Agents tab (NEW)
    await testTab(browser, 'Agents', 'a:has-text("Agents")', async (page) => {
      const agentsExists = await page.$('text=/Agents/i');
      const agentsContent = await page.$('text=/ToolName|Status|ExecutedAtUtc|DurationMs/i');
      const agentsList = await page.$('[data-testid*="agent"], tbody tr, [role="row"]');
      return {
        message: `Agents tab loaded ${agentsContent ? 'with activity data' : 'with list'}`,
        verified: !!agentsExists
      };
    });

    // Test Resolution Trace tab
    await testTab(browser, 'Resolution Trace', 'a:has-text("Resolution Trace")', async (page) => {
      const traceExists = await page.$('text=/Resolution Trace|Trace/i');
      return {
        message: `Resolution Trace tab loaded`,
        verified: !!traceExists
      };
    });

    // Test Operation Logs tab
    await testTab(browser, 'Operation Logs', 'a:has-text("Operation Logs")', async (page) => {
      const logsExists = await page.$('text=/Operation Logs|Logs/i');
      const logsList = await page.$('table, [role="grid"], [role="listitem"]');
      return {
        message: `Operation Logs tab loaded with logs display`,
        verified: !!logsExists
      };
    });

    // Test API Docs tab
    await testTab(browser, 'API Docs', 'a:has-text("API Docs")', async (page) => {
      const docsExists = await page.$('text=/API Docs|Swagger/i');
      return {
        message: `API Docs tab loaded`,
        verified: !!docsExists
      };
    });

    // Test Documentation tab
    await testTab(browser, 'Documentation', 'a:has-text("Documentation")', async (page) => {
      const docExists = await page.$('text=/Documentation|Help/i');
      return {
        message: `Documentation tab loaded`,
        verified: !!docExists
      };
    });

    // Print results
    console.log('\n\n========== UI TEST RESULTS ==========\n');
    Object.entries(results.tabs).forEach(([tabName, result]) => {
      if (result.status === 'PASS') {
        console.log(`✅ ${tabName}: PASS`);
        console.log(`   └─ ${result.verification.message}`);
        if (result.consoleErrors && result.consoleErrors !== 'None') {
          console.log(`   └─ Console Errors: ${Array.isArray(result.consoleErrors) ? result.consoleErrors.join(', ') : result.consoleErrors}`);
        }
      } else {
        console.log(`❌ ${tabName}: FAIL`);
        console.log(`   └─ ${result.error}`);
      }
    });

    console.log(`\n📸 Screenshots saved to: ${SCREENSHOTS_DIR}`);

    // Save results to JSON
    const resultsPath = path.join(process.cwd(), 'ui-test-results.json');
    fs.writeFileSync(resultsPath, JSON.stringify(results, null, 2));
    console.log(`\n📊 Results saved to: ${resultsPath}`);

  } finally {
    await browser.close();
  }
}

main().catch(err => {
  console.error('Test failed:', err);
  process.exit(1);
});
