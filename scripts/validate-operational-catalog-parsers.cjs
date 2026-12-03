// Standalone checks of actual catalog parser functions, not the Angular runtime.
// Run after npm ci in web/ach-interbank-ui, or with NODE_PATH pointing to TypeScript.
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
let ts;
try { ts = require(path.join(__dirname, '../web/ach-interbank-ui/node_modules/typescript')); }
catch { ts = require('typescript'); }
const app = path.join(__dirname, '../web/ach-interbank-ui/src/app');
const read = file => ts.createSourceFile(file, fs.readFileSync(file, 'utf8'), ts.ScriptTarget.Latest, true);
let total = 0;
for (const kind of ['account', 'transaction']) {
  const title = kind[0].toUpperCase() + kind.slice(1);
  const enums = read(path.join(app, 'core/models/transaction-types.model.ts'));
  const service = read(path.join(app, `core/services/${kind}-types-catalog.service.ts`));
  const enumNode = enums.statements.find(n => ts.isEnumDeclaration(n) && n.name.text === `${title}TypeEnum`);
  const parserNode = service.statements.find(n => ts.isFunctionDeclaration(n) && n.name?.text === `parse${title}Types`);
  assert.ok(enumNode && parserNode);
  const code = ts.transpileModule(enumNode.getText() + '\n' + parserNode.getText(), { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText;
  const context = { exports: {} };
  vm.runInNewContext(code, context);
  const parse = rows => JSON.parse(JSON.stringify(context.exports[`parse${title}Types`](rows)));
  const row = (code, state) => ({ code: String(code), name: `Tipo ${code}`, ...(state === undefined ? {} : { isActive: state }) });
  const cases = [
    () => assert.deepEqual(parse([row(2, true), row(1, false)]), [{ code: 1, name: 'Tipo 1', isActive: false }, { code: 2, name: 'Tipo 2' }]),
    () => assert.equal(parse([row(1)]).length, 1),
    () => assert.deepEqual(parse([]), []),
    () => assert.throws(() => parse([row(0)])),
    () => assert.throws(() => parse([row(kind === 'account' ? 4 : 6)])),
    () => assert.throws(() => parse([row('01')])),
    () => assert.throws(() => parse([row(1), row(1, false)])),
    () => assert.throws(() => parse([{ code: '1', name: ' ' }])),
    () => assert.throws(() => parse([row(1, 'false')])),
    () => assert.throws(() => parse(null)),
    () => assert.throws(() => parse([{ code: 1, name: 'Tipo' }])),
    () => assert.equal(parse([row(1, false), row(2, true)]).filter(x => x.isActive !== false).length, 1),
  ];
  cases.forEach(check => check());
  console.log(`${kind}-types: ${cases.length}/${cases.length}`); total += cases.length;
}
console.log(`Total: ${total}/${total} checks of pure parser functions.`);
