import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { resolve, relative, dirname, sep } from 'node:path';
import ts from 'typescript';

const allowed = {
  editor: ['core', 'ui-kit', 'resume-components', 'design-studio'],
  recipient: ['ui-kit', 'resume-components'],
  core: [],
  'ui-kit': [],
  'resume-components': ['ui-kit'],
  'design-studio': ['ui-kit', 'resume-components'],
};

function checkImport(owner, file, specifier) {
  if (specifier.startsWith('.') || specifier.startsWith('/')) {
    const target = resolve(dirname(file), specifier);
    const path = relative(resolve('projects', owner), target);
    assert(!path.startsWith('..' + sep), 'Cross-project relative import: ' + specifier);
    return;
  }
  const library = specifier.split('/')[0];
  if (Object.hasOwn(allowed, library)) {
    assert.equal(specifier, library, 'Deep import: ' + specifier);
    assert(allowed[owner].includes(library), owner + ' cannot import ' + library);
  }
  assert(!/^(projects|dist)\//.test(specifier), 'Private import: ' + specifier);
}

function checkFile(owner, file) {
  const source = ts.createSourceFile(file, readFileSync(file, 'utf8'), ts.ScriptTarget.Latest);
  function visit(node) {
    let target;
    if (ts.isImportDeclaration(node) || ts.isExportDeclaration(node)) target = node.moduleSpecifier;
    if (ts.isCallExpression(node) && node.expression.kind === ts.SyntaxKind.ImportKeyword)
      target = node.arguments[0];
    if (ts.isImportTypeNode(node) && ts.isLiteralTypeNode(node.argument))
      target = node.argument.literal;
    if (target && ts.isStringLiteralLike(target)) checkImport(owner, file, target.text);
    ts.forEachChild(node, visit);
  }
  visit(source);
}

const fixture = 'projects/recipient/src/check.ts';
for (const bad of ['core', 'resume-components/src/private', '../../ui-kit/src/private']) {
  assert.throws(() => checkImport('recipient', fixture, bad), assert.AssertionError);
}
checkImport('recipient', fixture, 'resume-components');

const config = ts.readConfigFile('tsconfig.json', ts.sys.readFile).config;
assert(config.compilerOptions.strict && config.angularCompilerOptions.strictTemplates);
const { projects } = JSON.parse(readFileSync('angular.json', 'utf8'));
assert.deepEqual(Object.keys(projects).sort(), Object.keys(allowed).sort());
for (const [name, project] of Object.entries(projects)) {
  assert(project.architect.test && project.architect.build, 'Missing targets for ' + name);
  const root = resolve(project.root, 'src');
  for (const file of readdirSync(root, { recursive: true })) {
    if (file.endsWith('.ts')) checkFile(name, resolve(root, file));
  }
}
console.log('Verified all six Angular projects, strict settings and negative import fixtures.');
