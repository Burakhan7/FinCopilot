import { bankaIslemi } from "@/bff/banka";

export const dynamic = "force-dynamic";
export const runtime = "nodejs";

export const GET = (istek: Request) => bankaIslemi(istek);
export const POST = (istek: Request) => bankaIslemi(istek);
export const PUT = (istek: Request) => bankaIslemi(istek);
export const DELETE = (istek: Request) => bankaIslemi(istek);
