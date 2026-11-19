/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_DEMO_BIDDER_ID?: string;
  readonly VITE_DEMO_SELLER_ID?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
