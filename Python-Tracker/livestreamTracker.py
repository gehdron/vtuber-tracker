import mediapipe as mp
import cv2 as cv 
import time

cap = cv.VideoCapture(0)
timeStart = time.monotonic()
if not cap.isOpened():
    print("Cannot Open Camera")
    exit()
while True:
    ret, frame = cap.read()
    timestamp_ms = int((time.monotonic() - timeStart)*1000)
    if not ret:
        print("Cannot resolve frame (stream end?). Exiting...")
        break
    rgb_frame = cv.cvtColor(frame, cv.COLOR_BGR2RGB)
    cv.imshow('frame', rgb_frame)
    if cv.waitKey(1) == ord('q'):
        break

BaseOptions = mp.tasks.BaseOptions
FaceLandmarker = mp.tasks.vision.FaceLandmarker
FaceLandmarkerOptions = mp.tasks.vision.FaceLandmarkerOptions
VisionRunningMode = mp.tasks.vision.RunningMode

def on_result(result, output_image: mp.Image, timestamp_ms: int):
    print(f"Detected {len(result.face_landmarks)} face(s) at {timestamp_ms} ms")

options = FaceLandmarkerOptions(
    base_options=BaseOptions(model_asset_path="face_landmarker.task"),
    running_mode=VisionRunningMode.LIVE_STREAM,
    num_faces=1,
    output_face_blendshapes=True,
    result_callback=on_result,
)

with FaceLandmarker.create_from_options(options) as landmarker:
    # Async: automatically drops incoming camera frames when busy so results stay current
    mp_image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb_frame)
    landmarker.detect_async(mp_image, timestamp_ms)

cap.release()
cv.destroyAllWindows()