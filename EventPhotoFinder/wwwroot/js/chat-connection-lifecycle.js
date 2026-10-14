(() => {
    'use strict';
    window.ChatConnectionLifecycle = {
        attach(connection, callbacks = {}) {
            let leaving = false, starting = false, timer, generation = 0, stopping = Promise.resolve();
            const report = error => { if (!leaving) callbacks.error?.(error); };
            function retry(delay) {
                clearTimeout(timer);
                if (!leaving) timer = setTimeout(start, delay);
            }
            async function start() {
                if (leaving || starting) return;
                starting = true;
                const version = generation;
                try {
                    await stopping;
                    if (leaving || version !== generation || connection.state !== 'Disconnected') return;
                    await connection.start();
                    if (!leaving && version === generation) await callbacks.connected?.();
                } catch (error) { if (version === generation) { report(error); retry(10000); } }
                finally { starting = false; if (!leaving && version !== generation) retry(0); }
            }
            connection.onreconnecting(() => { if (!leaving) callbacks.offline?.(); });
            connection.onreconnected(() => { if (!leaving) Promise.resolve(callbacks.connected?.()).catch(report); });
            connection.onclose(() => { if (!leaving) { callbacks.offline?.(); retry(5000); } });
            window.addEventListener('pagehide', () => {
                leaving = true; generation++; clearTimeout(timer); callbacks.suspended?.();
                stopping = connection.stop().catch(() => {});
            });
            window.addEventListener('pageshow', event => { if (event.persisted) { leaving = false; retry(0); } });
            window.addEventListener('online', () => { if (!leaving) retry(0); });
            start();
            return { isActive: () => !leaving };
        }
    };
})();
