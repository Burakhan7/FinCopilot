import { vekil } from "@/bff/vekil";

export const dynamic = "force-dynamic";
export const runtime = "nodejs";

export const GET = (istek: Request) => vekil(istek);
export const POST = (istek: Request) => vekil(istek);
export const PUT = (istek: Request) => vekil(istek);
export const DELETE = (istek: Request) => vekil(istek);
export const PATCH = (istek: Request) => vekil(istek);
