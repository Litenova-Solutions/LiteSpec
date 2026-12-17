// The shared form creator refusal. Every web form builds on the shared
// Zod-backed form creator with a schema originating from @*/api/zod or
// @*/api/schemas, so field setup and field-level refusal display match
// across forms. A route, screen, or module component that draws a form
// element without importing that creator or binding a generated schema,
// or triggers a command mutation from a dialog or button outside a form,
// bypasses that shared contract. A hand-written runes module under the
// same folders builds its form the same way: a bare `createForm` call
// binds a generated schema, or the module calls a generated form factory
// that binds the schema itself.

import { fileNameOf } from "./markup.js";

/**
 * Whether the file is one the rule covers: a route, screen, or module
 * component file.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a covered file.
 */
function isScopedFile(fileName) {
  if (fileName.endsWith(".generated.ts") || fileName.endsWith(".generated.svelte.ts")) {
    return false;
  }
  if (!fileName.endsWith(".svelte") && !fileName.endsWith(".svelte.ts")) {
    return false;
  }
  return (
    fileName.includes("src/routes/") ||
    fileName.includes("src/lib/screens/") ||
    fileName.includes("src/lib/modules/")
  );
}

/**
 * Whether the file is a hand-written runes module the rule checks for
 * bare form creation: a `.svelte.ts` file in a scoped folder.
 * @param {string} fileName the normalized file name.
 * @returns {boolean} true for a scoped runes module.
 */
function isRunesModuleFile(fileName) {
  return isScopedFile(fileName) && fileName.endsWith(".svelte.ts");
}

/**
 * Whether an import source names the generated forms module of a screen
 * slice (`./forms.generated.svelte.ts`).
 * @param {string} source the import specifier.
 * @returns {boolean} true for the generated forms module.
 */
function isGeneratedFormsSource(source) {
  return source.endsWith("forms.generated.svelte.ts");
}

/**
 * Whether an imported name names a generated form factory, such as
 * `createSubmitExpenseForm`: a `create...Form` name.
 * @param {string} name the imported binding name.
 * @returns {boolean} true for a generated form factory name.
 */
function isGeneratedFormFactoryName(name) {
  return /^create[A-Za-z0-9]*Form$/.test(name);
}

/**
 * Whether an imported local name names a form creator: it carries the
 * form word with a creating, using, building, shared, or super marker,
 * such as `createExpenseForm` or the shared `superForm`.
 * @param {string} name the local imported name.
 * @returns {boolean} true when the name names the shared creator.
 */
function isFormCreatorName(name) {
  return /form/i.test(name) && /(create|creator|use|build|shared|super)/i.test(name);
}

/**
 * Whether an import source names a generated API Zod schema module
 * (`@scope/api/zod` or `@scope/api/schemas`).
 * @param {string} source the import specifier.
 * @returns {boolean} true for a generated API schema import source.
 */
function isSchemaImportSource(source) {
  return /^@[^/]+\/api\/(?:zod|schemas)(?:$|[./])/.test(source);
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
 * Identifier names bound by a variable declarator pattern.
 * @param {object | null | undefined} pattern the declarator id pattern.
 * @param {string[]} [found] accumulated names.
 * @returns {string[]} the bound identifier names.
 */
function boundNamesOf(pattern, found = []) {
  if (!pattern || typeof pattern !== "object") {
    return found;
  }
  if (pattern.type === "Identifier") {
    found.push(pattern.name);
    return found;
  }
  if (pattern.type === "ArrayPattern") {
    for (const element of pattern.elements ?? []) {
      boundNamesOf(element, found);
    }
    return found;
  }
  if (pattern.type === "ObjectPattern") {
    for (const property of pattern.properties ?? []) {
      if (property.type === "Property") {
        boundNamesOf(property.value, found);
      } else if (property.type === "RestElement") {
        boundNamesOf(property.argument, found);
      }
    }
    return found;
  }
  if (pattern.type === "AssignmentPattern") {
    boundNamesOf(pattern.left, found);
  }
  return found;
}

/**
 * Whether an AST subtree references any identifier whose name is in `names`
 * as a value expression (not merely as a non-computed object property key).
 * @param {unknown} node an AST node or array of nodes.
 * @param {ReadonlySet<string>} names the identifier names to look for.
 * @param {Set<object>} [seen] visited nodes.
 * @returns {boolean} true when a matching identifier reference is found.
 */
function referencesAnyIdentifier(node, names, seen = new Set()) {
  if (names.size === 0) {
    return false;
  }
  if (Array.isArray(node)) {
    return node.some((child) => referencesAnyIdentifier(child, names, seen));
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string" || seen.has(node)) {
    return false;
  }
  seen.add(node);
  if (node.type === "Identifier") {
    return names.has(node.name);
  }
  if (node.type === "Property") {
    if (node.computed && referencesAnyIdentifier(node.key, names, seen)) {
      return true;
    }
    return referencesAnyIdentifier(node.value, names, seen);
  }
  if (node.type === "MemberExpression") {
    if (referencesAnyIdentifier(node.object, names, seen)) {
      return true;
    }
    return node.computed ? referencesAnyIdentifier(node.property, names, seen) : false;
  }
  for (const key of Object.keys(node)) {
    if (key !== "parent" && key !== "loc" && key !== "range" && referencesAnyIdentifier(node[key], names, seen)) {
      return true;
    }
  }
  return false;
}

/**
 * Compute all local identifiers holding schemas derived from `@scope/api/zod`
 * or `@scope/api/schemas`.
 * @param {Set<string>} schemaImports imported schema identifiers.
 * @param {object[]} declarators variable declarators in the file.
 * @returns {Set<string>} all imported and locally derived schema names.
 */
function resolveSchemaBindings(schemaImports, declarators) {
  const derived = new Set(schemaImports);
  if (derived.size === 0) {
    return derived;
  }
  let changed = true;
  while (changed) {
    changed = false;
    for (const declarator of declarators) {
      if (!declarator.init || !referencesAnyIdentifier(declarator.init, derived)) {
        continue;
      }
      for (const name of boundNamesOf(declarator.id)) {
        if (!derived.has(name)) {
          derived.add(name);
          changed = true;
        }
      }
    }
  }
  return derived;
}

/**
 * The dotted tag name of a Svelte element node, or an empty string.
 * @param {object} node the SvelteElement node.
 * @returns {string} the element name.
 */
function elementNameOf(node) {
  if (!node?.name) {
    return "";
  }
  if (typeof node.name.name === "string") {
    return node.name.name;
  }
  if (node.name.type === "SvelteMemberExpressionName") {
    const parts = [];
    let current = node.name;
    while (current?.type === "SvelteMemberExpressionName") {
      if (current.property?.name) {
        parts.unshift(current.property.name);
      }
      current = current.object;
    }
    if (current?.name) {
      parts.unshift(current.name);
    }
    return parts.join(".");
  }
  return "";
}

/**
 * Whether an element name represents a button or dialog trigger element.
 * @param {string} tagName the element name.
 * @returns {boolean} true for a button or dialog element.
 */
function isButtonOrDialogElement(tagName) {
  if (tagName === "button") {
    return true;
  }
  return /(?:^|\.)(?:[A-Za-z]*Button|[A-Za-z]*Dialog|[A-Za-z]*Modal|[A-Za-z]*Sheet|[A-Za-z]*Drawer)(?:\.|$)/.test(
    tagName,
  );
}

/**
 * Whether a Svelte element sits inside an enclosing `<form>` element.
 * @param {object} element the SvelteElement node.
 * @returns {boolean} true when enclosed in a `<form>`.
 */
function isInsideForm(element) {
  let current = element.parent;
  while (current) {
    if (current.type === "SvelteElement" && elementNameOf(current) === "form") {
      return true;
    }
    current = current.parent;
  }
  return false;
}

/**
 * Event handler expressions attached to a button or dialog element.
 * @param {object} element the SvelteElement node.
 * @returns {{ node: object, expression: object }[]} handler nodes and expressions.
 */
function handlerExpressionsOf(element) {
  const found = [];
  for (const attribute of element.startTag?.attributes ?? []) {
    if (
      attribute.type === "SvelteAttribute" &&
      typeof attribute.key?.name === "string" &&
      /^on[A-Za-z]/.test(attribute.key.name)
    ) {
      for (const part of attribute.value ?? []) {
        if (part.type === "SvelteMustacheTag" && part.expression) {
          found.push({ node: attribute, expression: part.expression });
        }
      }
    } else if (attribute.type === "SvelteDirective" && attribute.kind === "EventHandler" && attribute.expression) {
      found.push({ node: attribute, expression: attribute.expression });
    } else if (
      attribute.type === "SvelteShorthandAttribute" &&
      typeof attribute.key?.name === "string" &&
      /^on[A-Za-z]/.test(attribute.key.name) &&
      attribute.value
    ) {
      found.push({ node: attribute, expression: attribute.value });
    }
  }
  return found;
}

/**
 * Whether a name creates a TanStack Query mutation hook.
 * @param {string} name the callee name.
 * @returns {boolean} true for `createMutation` or `useMutation`.
 */
function isMutationHookCreator(name) {
  return name === "createMutation" || name === "useMutation";
}

/**
 * Whether an identifier or member property name names a command or mutation
 * trigger function (not the hook factory itself).
 * @param {string} name the function or variable name.
 * @returns {boolean} true when the name denotes a command or mutation call.
 */
function isCommandOrMutationName(name) {
  return /(?:Command|Mutation)$/.test(name) && !isMutationHookCreator(name);
}

/**
 * Callee name of a CallExpression, or empty string.
 * @param {object} callNode the CallExpression node.
 * @returns {string} the identifier or property name.
 */
function callNameOf(callNode) {
  const callee = unwrapExpression(callNode?.callee);
  if (callee?.type === "Identifier") {
    return callee.name;
  }
  if (callee?.type === "MemberExpression" && !callee.computed && callee.property?.type === "Identifier") {
    return callee.property.name;
  }
  return "";
}

/**
 * Dotted `"object.property"` key for a simple non-computed member expression,
 * or empty string.
 * @param {object | null | undefined} node the MemberExpression node.
 * @returns {string} the `"object.property"` key or empty string.
 */
function memberKeyOf(node) {
  const inner = unwrapExpression(node);
  if (
    inner?.type === "MemberExpression" &&
    !inner.computed &&
    inner.object?.type === "Identifier" &&
    inner.property?.type === "Identifier"
  ) {
    return `${inner.object.name}.${inner.property.name}`;
  }
  return "";
}

/**
 * Whether a CallExpression directly invokes a command mutation (`.mutate(...)`,
 * `.mutateAsync(...)`, a mutation hook variable, a destructured mutate function,
 * a known object-literal mutation handler, or `*Command(...)`/`*Mutation(...)`).
 * @param {object} callNode the CallExpression node.
 * @param {ReadonlySet<string>} mutationVars variables created via `createMutation`/`useMutation`.
 * @param {ReadonlySet<string>} destructuredMutateFns destructured `mutate`/`mutateAsync` identifiers.
 * @param {ReadonlySet<string>} mutationMemberHandlers object-literal mutation handler keys.
 * @returns {boolean} true when the call triggers a command mutation.
 */
function isDirectMutationCall(callNode, mutationVars, destructuredMutateFns, mutationMemberHandlers) {
  const callee = unwrapExpression(callNode?.callee);
  if (callee?.type === "MemberExpression" && !callee.computed && callee.property?.type === "Identifier") {
    const prop = callee.property.name;
    if (prop === "mutate" || prop === "mutateAsync") {
      return true;
    }
    if (isCommandOrMutationName(prop)) {
      return true;
    }
    return mutationMemberHandlers.has(memberKeyOf(callee));
  }
  if (callee?.type === "Identifier") {
    return (
      mutationVars.has(callee.name) ||
      destructuredMutateFns.has(callee.name) ||
      isCommandOrMutationName(callee.name)
    );
  }
  return false;
}

/**
 * Whether an expression or function body triggers a command mutation directly
 * or through a known mutation handler reference.
 * @param {unknown} node the AST node to inspect.
 * @param {ReadonlySet<string>} mutationVars variables bound to mutation hooks.
 * @param {ReadonlySet<string>} destructuredMutateFns destructured `mutate`/`mutateAsync` identifiers.
 * @param {ReadonlySet<string>} mutationHandlers function names that trigger mutations.
 * @param {ReadonlySet<string>} mutationMemberHandlers object-literal mutation handler keys.
 * @param {Set<object>} [seen] visited nodes.
 * @returns {boolean} true when a mutation trigger is present.
 */
function triggersMutation(
  node,
  mutationVars,
  destructuredMutateFns,
  mutationHandlers,
  mutationMemberHandlers,
  seen = new Set(),
) {
  if (Array.isArray(node)) {
    return node.some((child) =>
      triggersMutation(child, mutationVars, destructuredMutateFns, mutationHandlers, mutationMemberHandlers, seen),
    );
  }
  if (!node || typeof node !== "object" || typeof node.type !== "string" || seen.has(node)) {
    return false;
  }
  seen.add(node);
  if (
    node.type === "CallExpression" &&
    isDirectMutationCall(node, mutationVars, destructuredMutateFns, mutationMemberHandlers)
  ) {
    return true;
  }
  if (
    node.type === "Identifier" &&
    (mutationHandlers.has(node.name) ||
      destructuredMutateFns.has(node.name) ||
      isCommandOrMutationName(node.name))
  ) {
    return true;
  }
  if (
    node.type === "MemberExpression" &&
    !node.computed &&
    node.property?.type === "Identifier" &&
    (node.property.name === "mutate" ||
      node.property.name === "mutateAsync" ||
      isCommandOrMutationName(node.property.name) ||
      mutationMemberHandlers.has(memberKeyOf(node)))
  ) {
    return true;
  }
  for (const key of Object.keys(node)) {
    if (
      key !== "parent" &&
      key !== "loc" &&
      key !== "range" &&
      triggersMutation(node[key], mutationVars, destructuredMutateFns, mutationHandlers, mutationMemberHandlers, seen)
    ) {
      return true;
    }
  }
  return false;
}

/** @type {import("eslint").Rule.RuleModule} */
const useSharedFormCreator = {
  meta: {
    type: "problem",
    docs: {
      description:
        "Require every form in a route, screen, or module component to build on the shared form creator with a schema originating from @*/api/zod or @*/api/schemas, refuse command mutations triggered from dialogs or buttons outside <form> elements, and refuse a bare createForm call with no generated schema binding in a hand-written .svelte.ts module. A generated form factory import stands because the generated controller binds the schema internally.",
    },
    messages: {
      missingFormCreator:
        "This form does not build on the shared form creator. Import the shared Zod-backed form creator and build the form on it, so field setup and refusal display match every other form.",
      missingFormSchema:
        "This form does not bind a validation schema from @*/api/zod or @*/api/schemas. Import the generated Zod schema and pass it to the shared form creator.",
      mutationOutsideForm:
        "Command mutation triggered from a dialog or button outside a <form> element. Submit mutations through a <form> built on the shared form creator.",
    },
    schema: [],
  },
  create(context) {
    const fileName = fileNameOf(context);
    if (!isScopedFile(fileName)) {
      return {};
    }
    /** @type {Set<string>} */
    const creatorImports = new Set();
    /** @type {Set<string>} */
    const generatedCreatorImports = new Set();
    /** @type {Set<string>} */
    const schemaImports = new Set();
    /** @type {object[]} */
    const forms = [];
    /** @type {object[]} */
    const declarators = [];
    /** @type {object[]} */
    const functionDecls = [];
    /** @type {object[]} */
    const calls = [];
    /** @type {{ element: object, handlers: { node: object, expression: object }[] }[]} */
    const outsideTriggers = [];

    return {
      /**
       * @param {object} node the import declaration node.
       */
      ImportDeclaration(node) {
        if (node.importKind === "type") {
          return;
        }
        const source = node.source?.value;
        for (const specifier of node.specifiers ?? []) {
          if (specifier.importKind === "type") {
            continue;
          }
          const local = specifier.local?.name;
          if (typeof local !== "string") {
            continue;
          }
          if (isFormCreatorName(local)) {
            creatorImports.add(local);
          }
          const imported =
            specifier.imported?.type === "Identifier"
              ? specifier.imported.name
              : specifier.imported?.type === "Literal" && typeof specifier.imported.value === "string"
                ? specifier.imported.value
                : null;
          if (
            typeof source === "string" &&
            isGeneratedFormsSource(source) &&
            typeof imported === "string" &&
            isGeneratedFormFactoryName(imported)
          ) {
            generatedCreatorImports.add(local);
          }
          if (typeof source === "string" && isSchemaImportSource(source)) {
            schemaImports.add(local);
          }
        }
      },
      VariableDeclarator(node) {
        declarators.push(node);
      },
      FunctionDeclaration(node) {
        functionDecls.push(node);
      },
      CallExpression(node) {
        calls.push(node);
      },
      /**
       * @param {object} node the Svelte element node.
       */
      SvelteElement(node) {
        const tag = elementNameOf(node);
        if (tag === "form") {
          forms.push(node);
          return;
        }
        if (isButtonOrDialogElement(tag) && !isInsideForm(node)) {
          const handlers = handlerExpressionsOf(node);
          if (handlers.length > 0) {
            outsideTriggers.push({ element: node, handlers });
          }
        }
      },
      "Program:exit"() {
        if (isRunesModuleFile(fileName)) {
          const schemaBindings = resolveSchemaBindings(schemaImports, declarators);
          for (const call of calls) {
            if (callNameOf(call) !== "createForm" || generatedCreatorImports.has(callNameOf(call))) {
              continue;
            }
            if (!referencesAnyIdentifier(call.arguments, schemaBindings)) {
              context.report({ node: call, messageId: "missingFormSchema" });
            }
          }
        }

        if (forms.length > 0) {
          if (creatorImports.size === 0) {
            for (const form of forms) {
              context.report({ node: form, messageId: "missingFormCreator" });
            }
          } else {
            const schemaBindings = resolveSchemaBindings(schemaImports, declarators);
            const creatorCalls = calls.filter(
              (call) => creatorImports.has(callNameOf(call)) && !generatedCreatorImports.has(callNameOf(call)),
            );
            const generatedCalls = calls.filter((call) => generatedCreatorImports.has(callNameOf(call)));
            if (creatorCalls.length === 0 && generatedCalls.length === 0) {
              for (const form of forms) {
                context.report({ node: form, messageId: "missingFormSchema" });
              }
            } else {
              for (const call of creatorCalls) {
                if (!referencesAnyIdentifier(call.arguments, schemaBindings)) {
                  context.report({ node: call, messageId: "missingFormSchema" });
                }
              }
            }
          }
        }

        if (outsideTriggers.length > 0) {
          /** @type {Set<string>} */
          const mutationVars = new Set();
          /** @type {Set<string>} */
          const destructuredMutateFns = new Set();
          for (const declarator of declarators) {
            const init = unwrapExpression(declarator.init);
            if (init?.type === "CallExpression" && isMutationHookCreator(callNameOf(init))) {
              if (declarator.id?.type === "Identifier") {
                mutationVars.add(declarator.id.name);
              } else if (declarator.id?.type === "ObjectPattern") {
                for (const property of declarator.id.properties ?? []) {
                  if (
                    property.type === "Property" &&
                    !property.computed &&
                    property.key?.type === "Identifier" &&
                    (property.key.name === "mutate" || property.key.name === "mutateAsync")
                  ) {
                    for (const name of boundNamesOf(property.value)) {
                      destructuredMutateFns.add(name);
                    }
                  }
                }
              }
            }
          }
          /** @type {Set<string>} */
          const mutationHandlers = new Set();
          /** @type {Set<string>} */
          const mutationMemberHandlers = new Set();
          let changed = true;
          while (changed) {
            changed = false;
            for (const fn of functionDecls) {
              const name = fn.id?.name;
              if (
                typeof name === "string" &&
                !mutationHandlers.has(name) &&
                triggersMutation(fn.body, mutationVars, destructuredMutateFns, mutationHandlers, mutationMemberHandlers)
              ) {
                mutationHandlers.add(name);
                changed = true;
              }
            }
            for (const declarator of declarators) {
              const init = unwrapExpression(declarator.init);
              if (
                (init?.type === "ArrowFunctionExpression" || init?.type === "FunctionExpression") &&
                triggersMutation(init.body, mutationVars, destructuredMutateFns, mutationHandlers, mutationMemberHandlers)
              ) {
                for (const name of boundNamesOf(declarator.id)) {
                  if (!mutationHandlers.has(name)) {
                    mutationHandlers.add(name);
                    changed = true;
                  }
                }
              } else if (init?.type === "ObjectExpression" && declarator.id?.type === "Identifier") {
                const objName = declarator.id.name;
                for (const prop of init.properties ?? []) {
                  if (prop.type !== "Property" || prop.computed) {
                    continue;
                  }
                  const propName =
                    prop.key?.type === "Identifier"
                      ? prop.key.name
                      : prop.key?.type === "Literal" && typeof prop.key.value === "string"
                        ? prop.key.value
                        : "";
                  if (!propName) {
                    continue;
                  }
                  const key = `${objName}.${propName}`;
                  if (mutationMemberHandlers.has(key)) {
                    continue;
                  }
                  const propVal = unwrapExpression(prop.value);
                  const isMut =
                    (propVal?.type === "ArrowFunctionExpression" || propVal?.type === "FunctionExpression")
                      ? triggersMutation(
                          propVal.body,
                          mutationVars,
                          destructuredMutateFns,
                          mutationHandlers,
                          mutationMemberHandlers,
                        )
                      : triggersMutation(
                          propVal,
                          mutationVars,
                          destructuredMutateFns,
                          mutationHandlers,
                          mutationMemberHandlers,
                        );
                  if (isMut) {
                    mutationMemberHandlers.add(key);
                    changed = true;
                  }
                }
              } else if (
                init &&
                declarator.id?.type === "Identifier" &&
                !mutationHandlers.has(declarator.id.name) &&
                triggersMutation(init, mutationVars, destructuredMutateFns, mutationHandlers, mutationMemberHandlers)
              ) {
                mutationHandlers.add(declarator.id.name);
                changed = true;
              }
            }
          }

          for (const trigger of outsideTriggers) {
            for (const handler of trigger.handlers) {
              if (
                triggersMutation(
                  handler.expression,
                  mutationVars,
                  destructuredMutateFns,
                  mutationHandlers,
                  mutationMemberHandlers,
                )
              ) {
                context.report({ node: handler.node, messageId: "mutationOutsideForm" });
              }
            }
          }
        }
      },
    };
  },
};

export default useSharedFormCreator;
