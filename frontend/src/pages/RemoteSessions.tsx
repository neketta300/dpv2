import { useEffect, useState, useCallback } from 'react';
import {
  Typography,
  Box,
  Chip,
} from '@mui/material';
import { DataGrid } from '@mui/x-data-grid';
import type { GridColDef, GridPaginationModel, GridSortModel } from '@mui/x-data-grid';
import { api } from '../services/api';

interface RemoteSession {
  id: string;
  adminId: string;
  workstationId: string;
  workstation: { hostname: string } | null;
  admin: { username: string } | null;
  startedAt: string;
  endedAt: string | null;
  status: string;
}

export default function RemoteSessions() {
  const [rows, setRows] = useState<RemoteSession[]>([]);
  const [loading, setLoading] = useState(true);
  const [paginationModel, setPaginationModel] = useState<GridPaginationModel>({
    page: 0,
    pageSize: 10,
  });
  const [sortModel, setSortModel] = useState<GridSortModel>([
    { field: 'startedAt', sort: 'desc' },
  ]);

  const fetchSessions = useCallback(async () => {
    try {
      setLoading(true);
      const response = await api.get<RemoteSession[]>('/remotesessions');
      setRows(response.data);
    } catch (err) {
      console.error('Failed to fetch remote sessions', err);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchSessions();
    const interval = setInterval(fetchSessions, 30000);
    return () => clearInterval(interval);
  }, [fetchSessions]);

  const columns: GridColDef<RemoteSession>[] = [
    {
      field: 'workstation',
      headerName: 'Рабочая станция',
      flex: 1,
      minWidth: 180,
      valueGetter: (_value, row) => row.workstation?.hostname ?? '—',
    },
    {
      field: 'admin',
      headerName: 'Администратор',
      width: 140,
      valueGetter: (_value, row) => row.admin?.username ?? '—',
    },
    {
      field: 'startedAt',
      headerName: 'Начало',
      width: 180,
      valueFormatter: (value: string) => {
        if (!value) return '—';
        return new Date(value).toLocaleString();
      },
    },
    {
      field: 'endedAt',
      headerName: 'Окончание',
      width: 180,
      valueFormatter: (value: string | null) => {
        if (!value) return '—';
        return new Date(value).toLocaleString();
      },
    },
    {
      field: 'status',
      headerName: 'Статус',
      width: 110,
      renderCell: (params) => {
        const isActive = params.value === 'active';
        return (
          <Chip
            label={isActive ? 'Активна' : 'Завершена'}
            color={isActive ? 'success' : 'default'}
            size="small"
            variant="outlined"
          />
        );
      },
    },
  ];

  return (
    <Box>
      <Typography variant="h4" gutterBottom>
        Удалённые сессии
      </Typography>

      <DataGrid
        rows={rows}
        columns={columns}
        loading={loading}
        paginationModel={paginationModel}
        onPaginationModelChange={setPaginationModel}
        pageSizeOptions={[5, 10, 25, 50]}
        sortModel={sortModel}
        onSortModelChange={setSortModel}
        disableRowSelectionOnClick
        density="compact"
      />
    </Box>
  );
}
