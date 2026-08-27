import cv2
import json
import os
from mediapipe.tasks import python
from mediapipe.tasks.python import vision

MODEL_PATH = "models/face_landmarker.task"
VIDEO_PATH = "src/2026-08-27 18-48-41.mp4"       # change this to your test video
OUTPUT_PATH = "output/tracking_data.json"

def main():
    base_options = python.BaseOptions(model_asset_path=MODEL_PATH)
    options = vision.FaceLandmarkerOptions(
        base_options=base_options,
        running_mode=vision.RunningMode.VIDEO,
        output_face_blendshapes=True,
        output_facial_transformation_matrixes=True,
        num_faces=1,
    )

    landmarker = vision.FaceLandmarker.create_from_options(options)

    cap = cv2.VideoCapture(VIDEO_PATH)
    if not cap.isOpened():
        raise RuntimeError(f"Could not open video: {VIDEO_PATH}")

    fps = cap.get(cv2.CAP_PROP_FPS)
    frame_interval_ms = 1000.0 / fps if fps > 0 else 33
    frames_out = []
    frame_index = 0

    print(f"Processing video at {fps:.2f} fps...")

    while True:
        success, frame_bgr = cap.read()
        if not success:
            break

        frame_rgb = cv2.cvtColor(frame_bgr, cv2.COLOR_BGR2RGB)
        import mediapipe as mp
        mp_image = mp.Image(image_format=mp.ImageFormat.SRGB, data=frame_rgb)

        timestamp_ms = int(frame_index * frame_interval_ms)
        result = landmarker.detect_for_video(mp_image, timestamp_ms)

        frame_data = {
            "frame": frame_index,
            "timestamp_ms": timestamp_ms,
            "face_blendshapes": {},
            "head_transform": None,
        }

        if result.face_blendshapes:
            for category in result.face_blendshapes[0]:
                frame_data["face_blendshapes"][category.category_name] = category.score

        if result.facial_transformation_matrixes:
            matrix = result.facial_transformation_matrixes[0]
            # Extract translation directly from the 4x4 matrix (last column)
            frame_data["head_transform"] = {
                "position": [float(matrix[0][3]), float(matrix[1][3]), float(matrix[2][3])],
                "matrix": [float(v) for row in matrix for v in row],  # full 4x4, row-major
            }

        frames_out.append(frame_data)
        frame_index += 1

        if frame_index % 30 == 0:
            print(f"  processed {frame_index} frames...")

    cap.release()
    landmarker.close()

    os.makedirs(os.path.dirname(OUTPUT_PATH), exist_ok=True)
    with open(OUTPUT_PATH, "w") as f:
        json.dump(frames_out, f)

    print(f"Done. Wrote {len(frames_out)} frames to {OUTPUT_PATH}")

if __name__ == "__main__":
    main()