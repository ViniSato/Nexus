const scripts = new Map();

export function loadScript(path, integrity) {
    if (!scripts.has(path)) scripts.set(path, new Promise((resolve, reject) => {
        const script = document.createElement("script");
        script.src = `https://cdn.jsdelivr.net/npm/${path}`;
        script.integrity = integrity;
        script.crossOrigin = "anonymous";
        script.referrerPolicy = "no-referrer";
        script.onload = resolve;
        script.onerror = () => {
            scripts.delete(path);
            script.remove();
            reject(new Error("Não foi possível carregar a biblioteca. Verifique a conexão e tente novamente."));
        };
        document.head.append(script);
    }));
    return scripts.get(path);
}
