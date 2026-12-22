# silah_pisir.py'nin ham haritalarını toparlar (silah_pisir.py kendisi çağırır; tek başına da çalışır):
#   - ao: az örnekli pişirme gürültülü ve düz yerde ~0,5 çıkar (yüksek/düşük model iç içe) → UV adacıkları içinde yumuşatılır,
#     düz yer 1 olacak şekilde ölçeklenir. Yoksa oyunda silah grenli ve koyu görünür.
#   - basecolor: adacıkların arasındaki siyah boşluk en yakın renkle dolar (uzakta mipmap kenarları karartmasın).
#   - roughness: silah.gdshader 0,85'i "düz yer" sayar (altı parlak, üstü mat), Tripo'nun değeri oraya ortalanır.
# python silah_harita.py <klasor> ...   (aynı klasörde bir kez çalıştır)
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter


def toparla(D):
    renk = np.asarray(Image.open(f'{D}/basecolor.png').convert('RGB'))
    ao = np.asarray(Image.open(f'{D}/ao.png').convert('L'), np.float32) / 255
    nor = np.asarray(Image.open(f'{D}/normal.png').convert('RGB'), np.int16)
    bos = (renk.max(2) == 0) & (np.abs(nor - (128, 128, 255)).max(2) <= 1)
    dolu = ~bos
    y, x = distance_transform_edt(bos, return_distances=False, return_indices=True)
    Image.fromarray(renk[y, x]).save(f'{D}/basecolor.png')
    w = dolu.astype(np.float32)
    yum = gaussian_filter(ao * w, 3) / np.maximum(gaussian_filter(w, 3), 1e-3)
    duz = np.percentile(yum[dolu], 65)
    yum = np.where(dolu, np.clip(yum / duz, 0, 1), 1)[y, x]
    Image.fromarray((yum * 255).astype(np.uint8)).save(f'{D}/ao.png')
    r = np.asarray(Image.open(f'{D}/roughness.png').convert('L'), np.float32) / 255
    r = np.clip(0.85 + (r - np.median(r[dolu])) * 0.5, 0.6, 1)[y, x]
    Image.fromarray((r * 255).astype(np.uint8)).save(f'{D}/roughness.png')


if __name__ == '__main__':
    for d in sys.argv[1:]: toparla(d)
