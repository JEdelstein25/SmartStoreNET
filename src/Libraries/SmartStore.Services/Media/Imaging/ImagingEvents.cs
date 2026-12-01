using SmartStore.Services.Media.Imaging;

namespace SmartStore.Services.Media
{
    /// <summary>
    /// Published before processing begins, but after the source has been loaded.
    /// </summary>
    public class ImageProcessingEvent
    {
        public ImageProcessingEvent(ProcessImageQuery query, IImage image)
        {
            Query = query;
            Image = image;
        }

        public ProcessImageQuery Query { get; private set; }
        public IImage Image { get; private set; }
    }

    /// <summary>
    /// Published after processing finishes.
    /// </summary>
    public class ImageProcessedEvent
    {
        public ImageProcessedEvent(ProcessImageQuery query, ProcessImageResult result)
        {
            Query = query;
            Result = result;
        }

        public ProcessImageQuery Query { get; private set; }
        public ProcessImageResult Result { get; private set; }
    }
}
