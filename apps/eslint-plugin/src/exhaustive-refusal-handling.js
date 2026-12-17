// The exhaustive refusal handling refusal. A page branches on the problem
// code, not on message text, and every declared refusal code is covered
// exhaustively through a TypeScript never check or
// ExhaustiveRefusalHandlers<T>. A switch on a refusal code with no default
// case, a bare default branch that hides unhandled codes, an else-if chain
// with no final else, or an untyped refusal map drops new refusals in
// silence.

import { fileNameOf, isGeneratedSyncFile } from "./markup.js";

/**
 * Whether the file is one the rule covers: a route, screen, or module file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a covered file.
 */
function isScopedFile(fileName) {
  return (
    fileName.includes("src/routes/") ||
    fileName.includes("src/lib/screens/") ||
    fileName.includes("src/lib/modules/")
  );
}

/**
 * Unwrap TypeScript and grouping wrappers around an expression.
 * @param {object | null | undefined} node the expression node.
 * @returns {object | null | undefined} the expression under the wrappers.
 */
function unwrapExpression(node) {
  let current = node;
  while (
    current &&
    (current.type === "TSAsExpression" ||
      current.type === "TSSatisfiesExpression" ||
      current.type === "TSNonNullExpression" ||
      current.type === "ChainExpression" ||
      current.type === "ParenthesizedExpression")
  ) {
    current = current.expression;
  }
  return current;
}

/**
 * The discriminant name a switch or comparison reads: an identifier name
 * or a member property name, or an empty string when it has neither.
 * @param {object | null | undefined} node the discriminant node.
 * @returns {string} the discriminant name.
 */
function discriminantNameOf(node) {
  const inner = unwrapExpression(node);
  if (inner?.type === "Identifier") {
    return inner.name;
  }
  if (inner?.type === "MemberExpression") {
    if (inner.computed) {
      return inner.property?.type === "Literal" && typeof inner.property.value === "string"
        ? inner.property.value
        : "";
    }
    return inner.property?.type === "Identifier" ? inner.property.name : "";
  }
  return "";
}

/**
 * Whether a name reads as a refusal discriminant: a code, status, kind,
 * state, or refusal field, or a problem or refusal value itself.
 * @param {string} name the discriminant name.
 * @returns {boolean} true for a refusal discriminant.
 */
function isRefusalName(name) {
  return /^(code|status|kind|state|refusalCode)$/i.test(name) || /refusal|problem/i.test(name);
}

/**
 * The refusal member a comparison reads, as normalized subject text, or null
 * when the comparison is not an equality check on a refusal code or
 * status against a literal.
 * @param {object} node the comparison node.
 * @param {object} sourceCode the source code of the file under lint.
 * @returns {{ subject: string, name: string, isCodeCheck: boolean } | null} comparison info, or null.
 */
function refusalComparisonOf(node, sourceCode) {
  if (node?.type !== "BinaryExpression" || !["===", "!==", "==", "!="].includes(node.operator)) {
    return null;
  }
  for (const [member, other] of [
    [node.left, node.right],
    [node.right, node.left],
  ]) {
    const name = discriminantNameOf(member);
    if (isRefusalName(name) && other?.type === "Literal") {
      const raw = sourceCode.getText ? sourceCode.getText(member) : name;
      const subject = raw.replace(/\?\./g, ".");
      const isCodeCheck =
        /^(code|refusalCode)$/i.test(name) ||
        /refusal|problem/i.test(name) ||
        typeof other.value === "string";
      return { subject, name, isCodeCheck };
    }
  }
  return null;
}

/**
 * Whether a call expression invokes a TypeScript exhaustiveness helper
 * such as `assertNever(code)` or `exhaustiveCheck(code)`.
 * @param {object} node the call expression node.
 * @returns {boolean} true when the call proves exhaustiveness.
 */
function isExhaustiveHelperCall(node) {
  if (node?.type !== "CallExpression" || (node.arguments ?? []).length === 0) {
    return false;
  }
  const callee = unwrapExpression(node.callee);
  const name =
    callee?.type === "Identifier"
      ? callee.name
      : callee?.type === "MemberExpression" && !callee.computed && callee.property?.type === "Identifier"
        ? callee.property.name
        : "";
  return /^(?:assertNever|exhaustive(?:Check)?|checkExhaustive|unreachable|failNever|never)$/i.test(name);
}

/**
 * Whether an AST subtree contains a compile-time exhaustiveness witness:
 * a `: never` variable binding, a `satisfies never` expression, or an
 * exhaustiveness helper call. Stops at nested function boundaries.
 * @param {unknown} node a node or list of nodes.
 * @returns {boolean} true when an exhaustiveness witness is present.
 */
function containsExhaustiveWitness(node) {
  if (Array.isArray(node)) {
    return node.some((child) => containsExhaustiveWitness(child));
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string") {
    return false;
  }
  if (
    node.type === "FunctionDeclaration" ||
    node.type === "FunctionExpression" ||
    node.type === "ArrowFunctionExpression"
  ) {
    return false;
  }
  if (
    node.type === "VariableDeclarator" &&
    node.id?.typeAnnotation?.typeAnnotation?.type === "TSNeverKeyword" &&
    node.init != null
  ) {
    return true;
  }
  if (node.type === "TSSatisfiesExpression" && node.typeAnnotation?.type === "TSNeverKeyword") {
    return true;
  }
  if (isExhaustiveHelperCall(node)) {
    return true;
  }
  for (const key of Object.keys(node)) {
    if (key !== "parent" && key !== "loc" && key !== "range" && containsExhaustiveWitness(node[key])) {
      return true;
    }
  }
  return false;
}

/**
 * The sibling statement list containing `node`, or null.
 * @param {object} node the statement node.
 * @returns {{ list: object[], index: number } | null} the enclosing list and index.
 */
function enclosingStatementList(node) {
  const parent = node.parent;
  const list = Array.isArray(parent?.body)
    ? parent.body
    : Array.isArray(parent?.consequent)
      ? parent.consequent
      : null;
  if (!list) {
    return null;
  }
  const index = list.indexOf(node);
  return index >= 0 ? { list, index } : null;
}

/**
 * The sibling statement immediately preceding `node` in its enclosing
 * statement list, or null.
 * @param {object} node the statement node.
 * @returns {object | null} the previous sibling statement, or null.
 */
function previousStatementBefore(node) {
  const info = enclosingStatementList(node);
  return info && info.index > 0 ? info.list[info.index - 1] : null;
}

/**
 * The sibling statement immediately following `node` in its enclosing
 * statement list, or null.
 * @param {object} node the statement node.
 * @returns {object | null} the next sibling statement, or null.
 */
function nextStatementAfter(node) {
  const info = enclosingStatementList(node);
  return info && info.index + 1 < info.list.length ? info.list[info.index + 1] : null;
}

/**
 * The simple name of a TypeScript type reference node.
 * @param {object | null | undefined} node the TSTypeReference node.
 * @returns {string} the type name, or empty string.
 */
function typeRefNameOf(node) {
  if (node?.type !== "TSTypeReference") {
    return "";
  }
  if (node.typeName?.type === "Identifier") {
    return node.typeName.name;
  }
  if (node.typeName?.type === "TSQualifiedName" && node.typeName.right?.type === "Identifier") {
    return node.typeName.right.name;
  }
  return "";
}

/**
 * The type arguments of a TypeScript type reference node.
 * @param {object} node the TSTypeReference node.
 * @returns {object[]} the type argument nodes.
 */
function typeArgsOf(node) {
  return node?.typeArguments?.params ?? node?.typeParameters?.params ?? [];
}

/**
 * Whether a type node is a non-exhaustive catch-all keyword (`string`,
 * `any`, `unknown`, or `never`).
 * @param {object | null | undefined} typeNode the type argument node.
 * @returns {boolean} true for a non-union catch-all type.
 */
function isCatchAllType(typeNode) {
  return (
    typeNode?.type === "TSStringKeyword" ||
    typeNode?.type === "TSAnyKeyword" ||
    typeNode?.type === "TSUnknownKeyword" ||
    typeNode?.type === "TSNeverKeyword"
  );
}

/**
 * File-extension suffixes that also match `<name>.<word>` so file maps are
 * not mistaken for refusal code keys.
 * @type {ReadonlySet<string>}
 */
const FILE_EXTENSIONS = new Set(["json", "ts", "js", "svelte", "css", "html", "md", "yaml", "yml", "png", "svg"]);

/**
 * Whether an object expression declares refusal-code property keys such as
 * `"expense.limit"` or `"authorization.forbidden"`.
 * @param {object} objectNode the ObjectExpression node.
 * @returns {boolean} true when at least one key matches a refusal code.
 */
function hasRefusalCodeKeys(objectNode) {
  for (const prop of objectNode.properties ?? []) {
    if (prop.type !== "Property" || prop.computed) {
      continue;
    }
    const key = prop.key?.type === "Literal" ? prop.key.value : null;
    if (typeof key !== "string") {
      continue;
    }
    const match = /^[a-z][a-z0-9-]*\.([a-z0-9-]+)$/.exec(key);
    if (match && !FILE_EXTENSIONS.has(match[1])) {
      return true;
    }
  }
  return false;
}

/**
 * Whether a variable name reads as a refusal lookup or handler map.
 * @param {string} name the variable name.
 * @returns {boolean} true when the name denotes a refusal map.
 */
function isRefusalMapName(name) {
  return /refusal/i.test(name) && /(?:handler|map|message|label|action|copy|text)s?$/i.test(name);
}

/**
 * Whether a type node is a valid `ExhaustiveRefusalHandlers<T>` reference.
 * @param {object | null | undefined} typeNode the type annotation node.
 * @returns {boolean} true when it is a non-catch-all ExhaustiveRefusalHandlers.
 */
function isExhaustiveHandlersType(typeNode) {
  if (typeRefNameOf(typeNode) !== "ExhaustiveRefusalHandlers") {
    return false;
  }
  const params = typeArgsOf(typeNode);
  return params.length > 0 && !isCatchAllType(params[0]);
}

/**
 * Whether a TypeScript type literal declares a catch-all index signature
 * such as `{ [k: string]: ... }`.
 * @param {object | null | undefined} typeNode the type annotation node.
 * @returns {boolean} true when an index signature is present.
 */
function hasIndexSignature(typeNode) {
  return (
    typeNode?.type === "TSTypeLiteral" &&
    (typeNode.members ?? []).some((member) => member.type === "TSIndexSignature")
  );
}

/** @type {import("eslint").Rule.RuleModule} */
const exhaustiveRefusalHandling = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Require exhaustive refusal handling via a TypeScript never check in switch statements and if chains, or ExhaustiveRefusalHandlers<T>, rather than bare default/else branches or untyped refusal maps.",
    },
    messages: {
      nonExhaustiveRefusal:
        '"{{name}}" dispatches refusals without exhaustive coverage. Handle every code with a never check in default or ExhaustiveRefusalHandlers<T>.',
      bareDefaultRefusal:
        '"{{name}}" uses a bare default branch that hides unhandled refusal codes. Prove exhaustiveness with a never check or ExhaustiveRefusalHandlers<T>.',
      bareElseRefusal:
        '"{{name}}" uses a bare else branch that hides unhandled refusal codes. Prove exhaustiveness with a never check or ExhaustiveRefusalHandlers<T>.',
      incompleteRefusalMap:
        '"{{name}}" maps refusal codes without ExhaustiveRefusalHandlers<T>. Type the handler map with ExhaustiveRefusalHandlers<T> so missing codes fail compilation.',
    },
    schema: [],
  },
  create(context) {
    if (isGeneratedSyncFile(context) || !isScopedFile(fileNameOf(context))) {
      return {};
    }
    const sourceCode = context.sourceCode ?? context.getSourceCode();
    /**
     * @param {object} node the switch statement node.
     */
    function checkSwitch(node) {
      const name = discriminantNameOf(node.discriminant);
      if (!isRefusalName(name)) {
        return;
      }
      const defaultCase = (node.cases ?? []).find((switchCase) => switchCase.test === null);
      if (defaultCase) {
        if (!containsExhaustiveWitness(defaultCase.consequent ?? [])) {
          context.report({
            node: defaultCase,
            messageId: "bareDefaultRefusal",
            data: { name },
          });
        }
        return;
      }
      const nextStatement = nextStatementAfter(node);
      if (nextStatement && containsExhaustiveWitness(nextStatement)) {
        return;
      }
      context.report({
        node: node.discriminant,
        messageId: "nonExhaustiveRefusal",
        data: { name },
      });
    }
    /**
     * @param {object} node the if statement node heading a chain or run.
     */
    function checkChain(node) {
      const info = refusalComparisonOf(node.test, sourceCode);
      if (info === null) {
        return;
      }
      const prev = previousStatementBefore(node);
      if (
        prev?.type === "IfStatement" &&
        prev.alternate === null &&
        refusalComparisonOf(prev.test, sourceCode)?.subject === info.subject
      ) {
        return;
      }
      let comparisons = 1;
      let current = node;
      while (current.alternate?.type === "IfStatement") {
        const nextInfo = refusalComparisonOf(current.alternate.test, sourceCode);
        if (nextInfo === null || nextInfo.subject !== info.subject) {
          break;
        }
        comparisons += 1;
        current = current.alternate;
      }
      if (current.alternate !== null) {
        if (!containsExhaustiveWitness(current.alternate)) {
          context.report({
            node: current.alternate,
            messageId: "bareElseRefusal",
            data: { name: info.name },
          });
        }
        return;
      }
      let lastIf = current;
      if (comparisons === 1) {
        for (;;) {
          const next = nextStatementAfter(lastIf);
          if (
            next?.type === "IfStatement" &&
            next.alternate === null &&
            refusalComparisonOf(next.test, sourceCode)?.subject === info.subject
          ) {
            comparisons += 1;
            lastIf = next;
          } else {
            break;
          }
        }
      }
      if (comparisons >= 2 || info.isCodeCheck) {
        const after = nextStatementAfter(lastIf);
        if (after && containsExhaustiveWitness(after)) {
          return;
        }
        context.report({
          node,
          messageId: "nonExhaustiveRefusal",
          data: { name: info.name },
        });
      }
    }
    /**
     * @param {object} node a TypeScript type reference node.
     */
    function checkTypeReference(node) {
      const name = typeRefNameOf(node);
      if (name === "Partial") {
        const inner = typeArgsOf(node)[0];
        const innerName = typeRefNameOf(inner);
        if (innerName === "ExhaustiveRefusalHandlers") {
          context.report({
            node,
            messageId: "incompleteRefusalMap",
            data: { name: "ExhaustiveRefusalHandlers" },
          });
          return;
        }
        if (innerName === "Record") {
          const keyType = typeArgsOf(inner)[0];
          const isDeclaratorType =
            (node.parent?.type === "TSTypeAnnotation" && node.parent.parent?.parent?.type === "VariableDeclarator") ||
            node.parent?.type === "TSSatisfiesExpression";
          if (!isDeclaratorType && /refusal/i.test(typeRefNameOf(keyType))) {
            context.report({
              node,
              messageId: "incompleteRefusalMap",
              data: { name: "Record" },
            });
          }
        }
        return;
      }
      if (name !== "ExhaustiveRefusalHandlers") {
        return;
      }
      if (node.parent?.type === "TSTypeParameterInstantiation" && typeRefNameOf(node.parent.parent) === "Partial") {
        return;
      }
      const params = typeArgsOf(node);
      if (params.length === 0 || isCatchAllType(params[0])) {
        context.report({
          node,
          messageId: "incompleteRefusalMap",
          data: { name: "ExhaustiveRefusalHandlers" },
        });
      }
    }
    /**
     * @param {object} node a variable declarator node.
     */
    function checkDeclarator(node) {
      if (node.id?.type !== "Identifier") {
        return;
      }
      const varName = node.id.name;
      const declaredType = node.id.typeAnnotation?.typeAnnotation ?? null;
      const satisfiesType = node.init?.type === "TSSatisfiesExpression" ? node.init.typeAnnotation : null;
      const effectiveType = declaredType ?? satisfiesType;
      const initObj = unwrapExpression(node.init);
      const hasRefusalShape =
        /refusal/i.test(varName) ||
        (initObj?.type === "ObjectExpression" && hasRefusalCodeKeys(initObj));

      if (typeRefNameOf(effectiveType) === "ExhaustiveRefusalHandlers") {
        return;
      }
      if (typeRefNameOf(effectiveType) === "Partial") {
        const inner = typeArgsOf(effectiveType)[0];
        if (typeRefNameOf(inner) === "ExhaustiveRefusalHandlers") {
          return;
        }
        const keyType = typeRefNameOf(inner) === "Record" ? typeArgsOf(inner)[0] : null;
        if (hasRefusalShape || /refusal/i.test(typeRefNameOf(keyType))) {
          context.report({
            node,
            messageId: "incompleteRefusalMap",
            data: { name: varName },
          });
        }
        return;
      }
      if (typeRefNameOf(effectiveType) === "Record") {
        const keyType = typeArgsOf(effectiveType)[0];
        if (isCatchAllType(keyType) && hasRefusalShape) {
          context.report({
            node,
            messageId: "incompleteRefusalMap",
            data: { name: varName },
          });
        }
        return;
      }
      if (hasIndexSignature(effectiveType) && hasRefusalShape) {
        context.report({
          node,
          messageId: "incompleteRefusalMap",
          data: { name: varName },
        });
        return;
      }
      if (
        initObj?.type === "ObjectExpression" &&
        !isExhaustiveHandlersType(effectiveType) &&
        effectiveType === null &&
        (isRefusalMapName(varName) || hasRefusalCodeKeys(initObj))
      ) {
        context.report({
          node,
          messageId: "incompleteRefusalMap",
          data: { name: varName },
        });
      }
    }
    return {
      SwitchStatement: checkSwitch,
      TSTypeReference: checkTypeReference,
      VariableDeclarator: checkDeclarator,
      IfStatement(node) {
        // Only the head of an else-if chain reports; an else-if is visited
        // again as its own statement, so skip a node that is another if's alternate.
        if (node.parent?.type === "IfStatement" && node.parent.alternate === node) {
          return;
        }
        checkChain(node);
      },
    };
  },
};

export default exhaustiveRefusalHandling;
