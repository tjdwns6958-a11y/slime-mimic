import asyncio, json, sys, os
from playwright.async_api import async_playwright
THREE=open('/tmp/t/package/build/three.min.js').read()
WRAP = """
;(function(){var O=THREE.WebGLRenderer;THREE.WebGLRenderer=function(p){var r=new O(p);var o=r.render;r.render=function(a,b){window.__scene=a;window.__cam=b;if(!window.__noRender)return o.apply(r,arguments);};window.__renderer=r;return r;};})();
"""
HARN=open('/tmp/critic/harness.js').read()
ARGS=['--no-sandbox','--use-gl=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']

async def new_page(pw, seed, render=False, touch=True):
    b = await pw.chromium.launch(executable_path='/usr/bin/google-chrome', args=ARGS, headless=True)
    ctx = await b.new_context(viewport={'width':390,'height':780}, has_touch=touch, device_scale_factor=1)
    page = await ctx.new_page()
    logs=[]
    page.on('console', lambda m: logs.append((m.type, m.text)))
    page.on('pageerror', lambda e: logs.append(('pageerror', str(e))))
    await page.route('**/three.min.js', lambda r: r.fulfill(body=THREE+WRAP, content_type='application/javascript'))
    await page.add_init_script(f"window.__SEED={seed};"+HARN)
    await page.goto('file:///home/claude/slime-mimic/index.html')
    await page.wait_for_function('window.__proto')
    if render: await page.evaluate('window.__noRender=false')
    return b, page, logs

async def run_session(pw, typ, seed, seconds=400):
    b, page, logs = await new_page(pw, seed)
    await page.evaluate(f"window.__startBot('{typ}')")
    frames = int(seconds*60)
    chunk=600
    for i in range(0, frames, chunk):
        await page.evaluate(f"window.__step({min(chunk, frames-i)})")
    res = await page.evaluate("({stats:window.__stats, toasts:window.__L.toasts, samples:window.__L.samples, st:window.__proto.st, gt:window.__gt})")
    res['logs']=logs; res['type']=typ; res['seed']=seed
    await b.close()
    return res

async def main():
    typ=sys.argv[1]; seeds=[int(x) for x in sys.argv[2].split(',')]; secs=int(sys.argv[3]) if len(sys.argv)>3 else 400
    async with async_playwright() as pw:
        for sd in seeds:
            r = await run_session(pw, typ, sd, secs)
            json.dump(r, open(f'/tmp/critic/res_{typ}_{sd}.json','w'), ensure_ascii=False)
            s=r['stats']
            print(typ, sd, 'gt',r['gt'],'first',s['firstMimic'],'transforms',s['transforms'],'presses',s['pressesInRange'],'hits',s['hits'],'dodges',s['dodges'],'und',r['st']['und'],r['st']['undB'],'logs',len(r['logs']), r['logs'][:2])
asyncio.run(main())
