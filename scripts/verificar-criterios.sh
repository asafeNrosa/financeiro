#!/usr/bin/env bash
# T-49 (C-16, D-65): confere que cada critério de aceite da specs/spec.md tem ao menos um teste passando
# com o identificador no nome (CA01_...), no back-end ou no front.
#
# Uso: scripts/verificar-criterios.sh
# Sai com 0 se todos os critérios estão cobertos e todos os testes passam; senão, com 1.
#
# Roda cada suíte uma vez. Os testes da Api usam o banco financeiro_test, como no dotnet test.
# A saída das suítes não é mostrada, porque um erro de conexão poderia trazer dados do servidor (C-31).
set -uo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)" || exit 1
cd "$raiz" || exit 1

for comando in dotnet node; do
  if ! command -v "$comando" > /dev/null; then
    echo "Erro: o comando '$comando' não foi encontrado." >&2
    exit 1
  fi
done
if [[ ! -x web/node_modules/.bin/ng ]]; then
  echo "Erro: instale as dependências do front antes (npm ci, na pasta web)." >&2
  exit 1
fi

umask 077
relatorios="$(mktemp -d)" || exit 1
trap 'rm -rf "$relatorios"' EXIT
trap 'exit 130' INT TERM

suites_com_erro=0

for projeto in tests/*/*.csproj; do
  nome="$(basename "$projeto" .csproj)"
  echo "Rodando os testes de $nome..." >&2
  if ! dotnet test "$projeto" --logger "trx;LogFileName=$nome.trx" --results-directory "$relatorios" \
    > /dev/null 2>&1 < /dev/null; then
    suites_com_erro=1
    echo "  Com erro. Detalhes: dotnet test $projeto" >&2
  fi
done

echo "Rodando os testes do front..." >&2
if ! (cd web && NG_CLI_ANALYTICS=false node_modules/.bin/ng test --watch=false --reporters=json \
  --output-file="$relatorios/front.json") > /dev/null 2>&1 < /dev/null; then
  suites_com_erro=1
  echo "  Com erro. Detalhes: npm test, na pasta web" >&2
fi

node - "$relatorios" "$suites_com_erro" << 'JS'
const fs = require('node:fs');
const path = require('node:path');

const [relatorios, suitesComErro] = process.argv.slice(2);
const erros = [];

const ler = (arquivo) => fs.readFileSync(arquivo, 'utf8');
const arquivos = (pasta, final) =>
  fs.readdirSync(pasta, { withFileTypes: true }).flatMap((item) => {
    const caminho = path.join(pasta, item.name);
    if (item.isDirectory()) {
      return ['bin', 'obj', 'node_modules'].includes(item.name) ? [] : arquivos(caminho, final);
    }
    return item.name.endsWith(final) ? [caminho] : [];
  });

/** Números dos critérios citados em um nome: CA01, CA1 ou CA-01, sem pegar pedaço de outra palavra ou número. */
const criteriosDoNome = (nome) =>
  new Set([...nome.matchAll(/(?<![A-Za-z0-9])CA-?0*(\d+)/g)].map((achado) => Number(achado[1])));

// ---------- Critérios da spec ----------

const secao = ler('specs/spec.md').match(/^## 9\. [^]*?(?=^## 10\. )/m)?.[0] ?? '';
const criterios = [...secao.matchAll(/^- \*\*CA-(\d+)\*\*/gm)].map((achado) => Number(achado[1]));
if (criterios.length === 0 || criterios.some((numero, i) => numero !== i + 1)) {
  erros.push('A seção 9 da specs/spec.md não tem os critérios em sequência, a partir do CA-01.');
}

// ---------- Resultados da execução: chave do teste -> [passou?] ----------

const resultados = new Map();
const falhas = new Set();
const registrar = (chave, passou, falhou, rotulo) => {
  resultados.set(chave, [...(resultados.get(chave) ?? []), passou]);
  if (falhou) falhas.add(rotulo);
};

const projetos = fs.readdirSync('tests').filter((nome) => fs.existsSync(`tests/${nome}/${nome}.csproj`));
for (const projeto of projetos) {
  const arquivo = path.join(relatorios, `${projeto}.trx`);
  if (!fs.existsSync(arquivo)) {
    erros.push(`Os testes de ${projeto} não geraram resultado.`);
    continue;
  }
  // testName: "Namespace.Classe.Metodo" ou "Namespace.Classe.Metodo(parametros)".
  for (const [tag] of ler(arquivo).matchAll(/<UnitTestResult\s[^>]*>/g)) {
    const nome = tag.match(/\stestName="([^"(]*)/)?.[1] ?? '';
    const situacao = tag.match(/\soutcome="([^"]*)"/)?.[1];
    const curto = nome.split('.').slice(-2).join('.');
    registrar(`${projeto}|${curto}`, situacao === 'Passed', situacao === 'Failed', `[${projeto}] ${curto}`);
  }
}

const relatorioDoFront = path.join(relatorios, 'front.json');
if (fs.existsSync(relatorioDoFront)) {
  for (const suite of JSON.parse(ler(relatorioDoFront)).testResults) {
    const arquivo = path.relative('web/src', suite.name);
    for (const teste of suite.assertionResults) {
      registrar(
        `front|${arquivo}|${teste.title}`, teste.status === 'passed', teste.status === 'failed',
        `[front] ${teste.title}`);
    }
  }
} else {
  erros.push('Os testes do front não geraram resultado.');
}

// ---------- Testes no código ----------

/** Fim (posição depois do parêntese que fecha) do trecho aberto em `inicio`, pulando o que está entre aspas. */
const fimDosParenteses = (texto, inicio) => {
  let abertos = 0;
  for (let i = inicio; i < texto.length; i++) {
    if (`'"\``.includes(texto[i])) {
      const aspas = texto[i];
      for (i++; i < texto.length && texto[i] !== aspas; i++) if (texto[i] === '\\') i++;
    } else if (texto[i] === '(') {
      abertos++;
    } else if (texto[i] === ')' && --abertos === 0) {
      return i + 1;
    }
  }
  return texto.length;
};

const testes = [];

for (const projeto of projetos) {
  for (const arquivo of arquivos(path.join('tests', projeto), '.cs')) {
    const codigo = ler(arquivo).replace(/^\s*\/\/.*$/gm, '');
    for (const achado of codigo.matchAll(/^\s*\[(?:Fact|Theory)\b[^]*?\bpublic\s+[^(]*?(\w+)\s*\(/gm)) {
      const classe = [...codigo.slice(0, achado.index).matchAll(/\bclass\s+(\w+)/g)].at(-1)?.[1];
      testes.push({
        nome: achado[1],
        origem: projeto.replace(/^Financeiro\.|\.Tests$/g, ''),
        execucoes: resultados.get(`${projeto}|${classe}.${achado[1]}`) ?? [],
      });
    }
  }
}

for (const arquivo of arquivos('web/src', '.spec.ts')) {
  const codigo = ler(arquivo).replace(/^\s*\/\/.*$/gm, '');
  for (const achado of codigo.matchAll(/(?<![\w.$])(?:it|test)((?:\.\w+)*)\s*(?=\()/g)) {
    let inicio = achado.index + achado[0].length;
    const comCasos = achado[1].endsWith('.each');
    if (comCasos) inicio = fimDosParenteses(codigo, inicio);
    const nome = codigo.slice(inicio).match(/^\s*\(\s*(['"`])((?:\\.|(?!\1)[^\\])*)\1/)?.[2];
    if (nome === undefined) continue;

    const prefixo = `front|${path.relative('web/src', arquivo)}|`;
    // No it.each, %s, %i, $campo etc. viram o valor de cada caso.
    const padrao = new RegExp(
      `^${nome.split(/%[a-zA-Z#$]|\$[\w.]+/).map((parte) => parte.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('.*')}$`, 's');
    const execucoes = comCasos
      ? [...resultados].filter(([chave]) => chave.startsWith(prefixo) && padrao.test(chave.slice(prefixo.length)))
        .flatMap(([, passou]) => passou)
      : resultados.get(prefixo + nome) ?? [];
    testes.push({ nome, origem: 'front', execucoes });
  }
}

// ---------- Tabela ----------

console.log('\n| Critério | Testes | Passou | Nomes dos testes |');
console.log('|----------|--------|--------|------------------|');
for (const numero of criterios) {
  const criterio = `CA-${String(numero).padStart(2, '0')}`;
  const doCriterio = testes.filter((teste) => criteriosDoNome(teste.nome).has(numero));
  const passou = (teste) => teste.execucoes.length > 0 && teste.execucoes.every(Boolean);
  const coberto = doCriterio.some(passou);

  if (doCriterio.length === 0) erros.push(`${criterio}: nenhum teste com o identificador no nome.`);
  else if (!coberto) erros.push(`${criterio}: nenhum teste passando.`);

  const nomes = doCriterio.map((teste) => {
    const aviso = passou(teste) ? '' : teste.execucoes.length === 0 ? ' (NÃO RODOU)' : ' (NÃO PASSOU)';
    return `[${teste.origem}] ${teste.nome}${aviso}`;
  });
  const colunas = [criterio.padEnd(8), String(doCriterio.length).padEnd(6), (coberto ? 'sim' : 'NÃO').padEnd(6)];
  console.log(`| ${colunas.join(' | ')} | ${nomes[0] ?? '-'} |`);
  for (const nome of nomes.slice(1)) console.log(`|          |        |        | ${nome} |`);
}

// ---------- Resumo ----------

for (const rotulo of falhas) erros.push(`Teste que falhou: ${rotulo}`);
if (suitesComErro !== '0' && erros.length === 0) erros.push('Uma das suítes terminou com erro.');

const execucoes = [...resultados.values()].flat();
console.log(`\n${criterios.length} critérios; ${execucoes.filter(Boolean).length} de ${execucoes.length} testes passaram.`);
if (erros.length > 0) {
  console.error(`\nERRO:\n${erros.map((erro) => `- ${erro}`).join('\n')}`);
  process.exit(1);
}
console.log('Todos os critérios têm ao menos um teste passando.');
JS
