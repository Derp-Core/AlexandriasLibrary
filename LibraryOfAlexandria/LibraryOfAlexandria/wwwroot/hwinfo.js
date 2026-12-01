// #region Hardware info
window.hwInfo = {
    get: function () {
        let gpu = "Unknown";
        try {
            const canvas = document.createElement("canvas");
            const gl = canvas.getContext("webgl") || canvas.getContext("experimental-webgl");
            const ext = gl && gl.getExtension("WEBGL_debug_renderer_info");
            if (ext) gpu = gl.getParameter(ext.UNMASKED_RENDERER_WEBGL);
        } catch { }

        return {
            cores: navigator.hardwareConcurrency || 0,
            deviceMemory: navigator.deviceMemory || 0,
            gpu: gpu
        };
    }
};
// #endregion