namespace TinyTactics.Core
{
    /// <summary>
    /// Interface chuẩn cho mọi đối tượng dùng ObjectPoolManager
    /// để reset trạng thái khi lấy ra khỏi Pool và dọn dẹp khi trả về Pool.
    /// </summary>
    public interface IPoolable
    {
        void OnSpawnFromPool();
        void OnReturnToPool();
    }
}
