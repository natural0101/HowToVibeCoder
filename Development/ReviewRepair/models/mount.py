from google.colab import drive
drive.mount('/content/drive', timeout_ms=300000)
import os
print('MOUNT_RESTORED',os.path.ismount('/content/drive'))
