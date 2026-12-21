// Development host only. Restrict changes to selection in the generated fixture.
const vscode = require('vscode');
const fs = require('fs');
const path = require('path');
exports.activate = context => {
    const dir = path.dirname(context.extensionPath);
    const id = path.basename(dir);
    if (!/^lab-[a-f0-9]{8}$/.test(id)) return;
    const fixture = path.join(dir, id + '.txt').toLowerCase();
    let last = '', commanded = false;
    const timer = setInterval(() => {
        const editor = vscode.window.activeTextEditor;
        if (!editor || editor.document.fileName.toLowerCase() !== fixture) return;
        if (!commanded && fs.existsSync(path.join(dir,'select.flag'))) {
            commanded = true;
            editor.selection = new vscode.Selection(1,2,1,10);
            return;
        }
        const sel = editor.selection;
        const summary = JSON.stringify({commanded, line:sel.start.line,
            length:editor.document.offsetAt(sel.end)-editor.document.offsetAt(sel.start),
            firstVisible:editor.visibleRanges[0]?.start.line});
        if (summary !== last) {
            fs.writeFileSync(path.join(dir,'monaco.json'),summary);
            last = summary;
        }
    },80);
    context.subscriptions.push({dispose(){ clearInterval(timer); }});
};
