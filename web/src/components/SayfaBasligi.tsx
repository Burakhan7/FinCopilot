export function SayfaBasligi({ baslik, alt }: { baslik: string; alt?: string }) {
  return (
    <div style={{ margin: "0 0 20px" }}>
      <h1 className="baslik1">{baslik}</h1>
      {alt && <p className="ikincil" style={{ margin: "4px 0 0" }}>{alt}</p>}
    </div>
  );
}
