export const versions = {
  release: '17.0.0',
  aspire: '17.0.1',
  legacyPreviewPattern: '9.0.7-alpha.*',
} as const;

export const images = {
  action: 'ievangelist/profanity-filter',
  api: 'ievangelist/profanity-filter-api',
  registry: 'ghcr.io',
} as const;

export const aspireAppHost = {
  csharpFile: 'apphost.cs',
  typescriptFile: 'apphost.mts',
  goFile: 'apphost.go',
  generatedModulePath: './.aspire/modules',
  builderModule: './.aspire/modules/aspire.mjs',
} as const;

export const imageReference = (image: string, tag = `v${versions.release}`) =>
  `${images.registry}/${image}:${tag}`;
