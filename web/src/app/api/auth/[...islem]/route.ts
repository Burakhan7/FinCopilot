import { kimlikIslemi } from "@/bff/kimlik";

export const dynamic = "force-dynamic";
export const runtime = "nodejs";

export const GET = (istek: Request) => kimlikIslemi(istek);
export const POST = (istek: Request) => kimlikIslemi(istek);
export const PUT = (istek: Request) => kimlikIslemi(istek);
export const DELETE = (istek: Request) => kimlikIslemi(istek);
