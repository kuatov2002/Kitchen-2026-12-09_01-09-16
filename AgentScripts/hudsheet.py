from PIL import Image
a=Image.open("Assets/Game/Art/Generated/hud_ladle.png"); b=Image.open("Assets/Game/Art/Generated/hud_soup.png"); print(a.size)
c=Image.open("Assets/Game/Art/Generated/hud_basket_empty.png").resize((300,300)); d=Image.open("Assets/Game/Art/Generated/basket.png").resize((300,300))
o=Image.new("RGBA",(a.width,a.height*2+340),(70,50,80,255)); o.alpha_composite(b,(0,0)); o.alpha_composite(a,(0,0)); o.alpha_composite(a,(0,a.height)); o.alpha_composite(c,(0,a.height*2+20)); o.alpha_composite(d,(340,a.height*2+20))
o.save("C:/Users/chann/AppData/Local/Temp/claude/s/811574341131/scratchpad/hud.png")
