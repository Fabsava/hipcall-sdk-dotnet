'use strict';

const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');

const {
  COMMENT_MARKER,
  getInput,
  normalizeSourceFilePath,
  mergeCoverageReports,
  resolveCoberturaFiles,
  matchChangedCsFiles,
  buildMarkdownReport,
  getStatusIcon,
  upsertStickyPrComment,
} = require('./index.js');

test('getInput supports CLI args, GitHub hyphenated env, underscored INPUT_ env, and plain env', () => {
  const prev = {
    a: process.env['INPUT_COBERTURA-PATH'],
    b: process.env.INPUT_COBERTURA_PATH,
    c: process.env.COBERTURA_PATH,
  };
  try {
    delete process.env['INPUT_COBERTURA-PATH'];
    delete process.env.INPUT_COBERTURA_PATH;
    delete process.env.COBERTURA_PATH;

    process.env.COBERTURA_PATH = 'from-plain.xml';
    assert.equal(getInput('cobertura-path', {}), 'from-plain.xml');

    process.env.INPUT_COBERTURA_PATH = 'from-underscore.xml';
    assert.equal(getInput('cobertura-path', {}), 'from-underscore.xml');

    process.env['INPUT_COBERTURA-PATH'] = 'from-gh.xml';
    assert.equal(getInput('cobertura-path', {}), 'from-gh.xml');

    assert.equal(getInput('cobertura-path', { 'cobertura-path': 'from-cli.xml' }), 'from-cli.xml');
  } finally {
    for (const [key, val] of [
      ['INPUT_COBERTURA-PATH', prev.a],
      ['INPUT_COBERTURA_PATH', prev.b],
      ['COBERTURA_PATH', prev.c],
    ]) {
      if (val === undefined) delete process.env[key];
      else process.env[key] = val;
    }
  }
});

function createTempDir() {
  return fs.mkdtempSync(path.join(os.tmpdir(), 'hipcall-cov-test-'));
}

test('normalizeSourceFilePath handles Windows, Linux root /, and GitHub runner paths', () => {
  // Windows coverlet <source>C:\repo\MyProject\</source>
  assert.equal(
    normalizeSourceFilePath(
      'Services\\UserService.cs',
      ['C:\\repo\\MyProject\\'],
      'C:\\repo'
    ),
    'MyProject/Services/UserService.cs'
  );

  // Linux coverlet <source>/</source> on custom workspace
  const linuxWorkspace = path.resolve('/workspace/my-repo');
  const posixWs = linuxWorkspace.replace(/\\/g, '/').replace(/^\/+/, '');
  assert.equal(
    normalizeSourceFilePath(
      `${posixWs}/src/App/Program.cs`,
      ['/'],
      linuxWorkspace
    ),
    'src/App/Program.cs'
  );

  // GitHub hosted runner path fallback
  assert.equal(
    normalizeSourceFilePath(
      'home/runner/work/HipcallSDK/HipcallSDK/Hipcall.Sdk/Auth/Token.cs',
      ['/'],
      '/completely/different/dir'
    ),
    'Hipcall.Sdk/Auth/Token.cs'
  );
});

test('mergeCoverageReports merges multiple Cobertura XML files without double-counting lines', () => {
  const tmpDir = createTempDir();
  try {
    const xml1 = `<?xml version="1.0" encoding="utf-8"?>
<coverage line-rate="0.5" branch-rate="0.5" lines-covered="1" lines-valid="2" branches-covered="1" branches-valid="2">
  <sources><source>${tmpDir}</source></sources>
  <packages><package name="P1"><classes>
    <class name="Foo" filename="Src/Foo.cs" line-rate="0.5" branch-rate="0.5">
      <lines>
        <line number="10" hits="1" branch="True" condition-coverage="50% (1/2)" />
        <line number="11" hits="0" branch="False" />
      </lines>
    </class>
  </classes></package></packages>
</coverage>`;

    const xml2 = `<?xml version="1.0" encoding="utf-8"?>
<coverage line-rate="1.0" branch-rate="1.0" lines-covered="2" lines-valid="2" branches-covered="2" branches-valid="2">
  <sources><source>${tmpDir}</source></sources>
  <packages><package name="P1"><classes>
    <class name="Foo" filename="Src/Foo.cs" line-rate="1.0" branch-rate="1.0">
      <lines>
        <line number="10" hits="2" branch="True" condition-coverage="100% (2/2)" />
        <line number="11" hits="3" branch="False" />
      </lines>
    </class>
    <class name="Bar" filename="Src/Bar.cs" line-rate="0.5" branch-rate="0">
      <lines>
        <line number="1" hits="1" branch="False" />
        <line number="2" hits="0" branch="False" />
      </lines>
    </class>
  </classes></package></packages>
</coverage>`;

    const f1 = path.join(tmpDir, 'proj1', 'coverage.cobertura.xml');
    const f2 = path.join(tmpDir, 'proj2', 'coverage.cobertura.xml');
    fs.mkdirSync(path.dirname(f1), { recursive: true });
    fs.mkdirSync(path.dirname(f2), { recursive: true });
    fs.writeFileSync(f1, xml1, 'utf8');
    fs.writeFileSync(f2, xml2, 'utf8');

    const discovered = resolveCoberturaFiles('**/coverage.cobertura.xml', tmpDir);
    assert.equal(discovered.length, 2);

    const merged = mergeCoverageReports(discovered, tmpDir);
    assert.equal(merged.summary.linesCovered, 3);
    assert.equal(merged.summary.linesValid, 4);
    assert.equal(merged.summary.linePct, 75);
    assert.equal(merged.summary.branchesCovered, 2);
    assert.equal(merged.summary.branchesValid, 2);
    assert.equal(merged.summary.branchPct, 100);
    assert.equal(merged.files.length, 2);
  } finally {
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
});

test('getStatusIcon respects configurable green and yellow thresholds', () => {
  assert.equal(getStatusIcon(80, 80, 60), '🟢');
  assert.equal(getStatusIcon(79.99, 80, 60), '🟡');
  assert.equal(getStatusIcon(60, 80, 60), '🟡');
  assert.equal(getStatusIcon(59.99, 80, 60), '🔴');
  assert.equal(getStatusIcon(null, 80, 60), '⚪');
});

test('buildMarkdownReport renders summary, changed files table, no-.cs message, and collapsible all files', () => {
  const report = {
    summary: {
      linesCovered: 85,
      linesValid: 100,
      linePct: 85,
      branchesCovered: 12,
      branchesValid: 20,
      branchPct: 60,
    },
    files: [
      {
        filename: 'Hipcall.Sdk/Auth/Token.cs',
        linesCovered: 50,
        linesValid: 50,
        linePct: 100,
        branchesCovered: 8,
        branchesValid: 10,
        branchPct: 80,
      },
      {
        filename: 'Hipcall.Sdk/Client/Factory.cs',
        linesCovered: 35,
        linesValid: 50,
        linePct: 70,
        branchesCovered: 4,
        branchesValid: 10,
        branchPct: 40,
      },
    ],
  };

  // With changed .cs file
  const mdWithChanges = buildMarkdownReport(
    report,
    ['Hipcall.Sdk/Client/Factory.cs', 'README.md'],
    { minGreen: 80, minYellow: 60, reportCount: 1 }
  );
  assert.ok(mdWithChanges.includes(COMMENT_MARKER));
  assert.ok(mdWithChanges.includes('🟢 **85.00%**'));
  assert.ok(mdWithChanges.includes('🟡 **60.00%**'));
  assert.ok(mdWithChanges.includes('85 / 100 lines'));
  assert.ok(mdWithChanges.includes('| `Hipcall.Sdk/Client/Factory.cs` | 🟡 70.00% | 🔴 40.00% | 35 / 50 |'));
  assert.ok(mdWithChanges.includes('<details>\n<summary>All Files Coverage</summary>'));

  // With no changed .cs files
  const mdNoCs = buildMarkdownReport(report, ['README.md', '.github/workflows/coverage.yml'], {
    minGreen: 80,
    minYellow: 60,
    reportCount: 1,
  });
  assert.ok(mdNoCs.includes('No `.cs` files were changed'));
});

test('matchChangedCsFiles matches exact paths and longest suffix paths', () => {
  const coverageFiles = [
    { filename: 'Src/A/User.cs', linesCovered: 1, linesValid: 1, linePct: 100, branchPct: null },
    { filename: 'Src/B/User.cs', linesCovered: 0, linesValid: 1, linePct: 0, branchPct: null },
  ];
  const res = matchChangedCsFiles(['Src/B/User.cs', 'Tests/UserTests.cs'], coverageFiles);
  assert.equal(res.hasChangedCs, true);
  assert.equal(res.matched.length, 1);
  assert.equal(res.matched[0].filename, 'Src/B/User.cs');
  assert.deepEqual(res.unmatched, ['Tests/UserTests.cs']);
});

test('upsertStickyPrComment creates new comment when absent and updates when marker exists', async () => {
  const calls = [];
  const originalFetch = global.fetch;

  try {
    // Case 1: no existing comment -> POST
    global.fetch = async (url, init) => {
      calls.push({ method: init.method, url, body: init.body });
      if (init.method === 'GET') {
        return { ok: true, json: async () => [{ id: 1, body: 'unrelated comment' }] };
      }
      return { ok: true, json: async () => ({ id: 42 }) };
    };

    await upsertStickyPrComment(
      { owner: 'hipcall', repo: 'sdk', pullNumber: 7 },
      'tok',
      `${COMMENT_MARKER}\nhello`
    );
    assert.equal(calls.length, 2);
    assert.equal(calls[1].method, 'POST');
    assert.ok(calls[1].url.endsWith('/repos/hipcall/sdk/issues/7/comments'));

    // Case 2: existing sticky comment -> PATCH
    calls.length = 0;
    global.fetch = async (url, init) => {
      calls.push({ method: init.method, url, body: init.body });
      if (init.method === 'GET') {
        return {
          ok: true,
          json: async () => [{ id: 99, body: `${COMMENT_MARKER}\nold report` }],
        };
      }
      return { ok: true, json: async () => ({ id: 99 }) };
    };

    await upsertStickyPrComment(
      { owner: 'hipcall', repo: 'sdk', pullNumber: 7 },
      'tok',
      `${COMMENT_MARKER}\nupdated report`
    );
    assert.equal(calls.length, 2);
    assert.equal(calls[1].method, 'PATCH');
    assert.ok(calls[1].url.endsWith('/repos/hipcall/sdk/issues/comments/99'));
  } finally {
    global.fetch = originalFetch;
  }
});
