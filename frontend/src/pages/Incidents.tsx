import { useEffect, useState, useCallback } from 'react';
import {
  Typography,
  Box,
  Chip,
  TextField,
  FormControl,
  InputLabel,
  Select,
  MenuItem,
  Button,
  Dialog,
  DialogTitle,
  DialogContent,
  DialogActions,
  IconButton,
  Tooltip,
} from '@mui/material';
import CheckCircleIcon from '@mui/icons-material/CheckCircle';
import DeleteIcon from '@mui/icons-material/Delete';
import { DataGrid } from '@mui/x-data-grid';
import type { GridColDef, GridPaginationModel, GridSortModel } from '@mui/x-data-grid';
import { api } from '../services/api';
import type { SelectChangeEvent } from '@mui/material';

interface Incident {
  id: string;
  workstationId: string;
  workstationName: string;
  deviceId: string | null;
  deviceName: string | null;
  severity: string;
  type: string;
  description: string;
  createdAt: string;
  resolvedAt: string | null;
  resolutionComment: string;
}

export default function Incidents() {
  const [rows, setRows] = useState<Incident[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('all');
  const [severityFilter, setSeverityFilter] = useState<string>('all');
  const [paginationModel, setPaginationModel] = useState<GridPaginationModel>({
    page: 0,
    pageSize: 10,
  });
  const [sortModel, setSortModel] = useState<GridSortModel>([
    { field: 'createdAt', sort: 'desc' },
  ]);
  const [resolveDialogOpen, setResolveDialogOpen] = useState(false);
  const [selectedIncident, setSelectedIncident] = useState<Incident | null>(null);
  const [resolveComment, setResolveComment] = useState('');
  const [resolving, setResolving] = useState(false);

  const fetchIncidents = useCallback(async () => {
    try {
      setLoading(true);
      const response = await api.get<Incident[]>('/incidents');
      setRows(response.data);
    } catch (err) {
      console.error('Failed to fetch incidents', err);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    fetchIncidents();
    const interval = setInterval(fetchIncidents, 30000);
    return () => clearInterval(interval);
  }, [fetchIncidents]);

  const handleStatusChange = (event: SelectChangeEvent) => {
    setStatusFilter(event.target.value);
    setPaginationModel((prev) => ({ ...prev, page: 0 }));
  };

  const handleSeverityChange = (event: SelectChangeEvent) => {
    setSeverityFilter(event.target.value);
    setPaginationModel((prev) => ({ ...prev, page: 0 }));
  };

  const openResolveDialog = (incident: Incident) => {
    setSelectedIncident(incident);
    setResolveComment('');
    setResolveDialogOpen(true);
  };

  const closeResolveDialog = () => {
    setResolveDialogOpen(false);
    setSelectedIncident(null);
  };

  const handleResolve = async () => {
    if (!selectedIncident) return;
    try {
      setResolving(true);
      await api.patch(`/incidents/${selectedIncident.id}/resolve`, {
        comment: resolveComment,
      });
      closeResolveDialog();
      fetchIncidents();
    } catch (err) {
      console.error('Failed to resolve incident', err);
    } finally {
      setResolving(false);
    }
  };

  const handleDelete = async (incident: Incident) => {
    if (!confirm(`Удалить инцидент «${incident.description}»?`)) return;
    try {
      await api.delete(`/incidents/${incident.id}`);
      fetchIncidents();
    } catch (err: any) {
      alert(err.response?.data?.message || 'Ошибка удаления инцидента');
    }
  };

  const severityLabels: Record<string, string> = {
    critical: 'Критическая',
    high: 'Высокая',
    medium: 'Средняя',
    low: 'Низкая',
  };

  const getSeverityColor = (severity: string) => {
    switch (severity.toLowerCase()) {
      case 'critical':
        return 'error';
      case 'high':
        return 'warning';
      case 'medium':
        return 'info';
      case 'low':
        return 'success';
      default:
        return 'default';
    }
  };

  const filteredRows = rows.filter((row) => {
    const matchesSearch =
      search === '' ||
      row.description.toLowerCase().includes(search.toLowerCase()) ||
      row.workstationName.toLowerCase().includes(search.toLowerCase()) ||
      (row.deviceName && row.deviceName.toLowerCase().includes(search.toLowerCase()));

    const matchesStatus =
      statusFilter === 'all'
        ? true
        : statusFilter === 'resolved'
        ? row.resolvedAt !== null
        : row.resolvedAt === null;

    const matchesSeverity =
      severityFilter === 'all' || row.severity.toLowerCase() === severityFilter;

    return matchesSearch && matchesStatus && matchesSeverity;
  });

  const columns: GridColDef<Incident>[] = [
    {
      field: 'severity',
      headerName: 'Важность',
      width: 100,
      renderCell: (params) => (
        <Chip
          label={severityLabels[(params.value as string).toLowerCase()] || (params.value as string)}
          color={getSeverityColor(params.value as string) as 'error' | 'warning' | 'info' | 'success' | 'default'}
          size="small"
        />
      ),
    },
    {
      field: 'type',
      headerName: 'Тип',
      width: 130,
    },
    {
      field: 'description',
      headerName: 'Описание',
      flex: 1,
      minWidth: 250,
    },
    {
      field: 'workstationName',
      headerName: 'Рабочая станция',
      width: 160,
    },
    {
      field: 'deviceName',
      headerName: 'Устройство',
      width: 140,
      valueGetter: (_value, row) => row.deviceName ?? '—',
    },
    {
      field: 'createdAt',
      headerName: 'Создан',
      width: 170,
      valueFormatter: (value: string) => {
        if (!value) return '—';
        return new Date(value).toLocaleString();
      },
    },
    {
      field: 'status',
      headerName: 'Статус',
      width: 110,
      sortable: false,
      renderCell: (params) => {
        const isResolved = params.row.resolvedAt !== null;
        return (
          <Chip
            label={isResolved ? 'Решён' : 'Открыт'}
            color={isResolved ? 'success' : 'error'}
            size="small"
            variant="outlined"
          />
        );
      },
    },
    {
      field: 'actions',
      headerName: 'Действия',
      width: 120,
      sortable: false,
      filterable: false,
      renderCell: (params) => {
        const isResolved = params.row.resolvedAt !== null;
        return (
          <Box sx={{ display: 'flex', gap: 0.5 }}>
            <Tooltip title={isResolved ? 'Уже решён' : 'Решить инцидент'}>
              <span>
                <IconButton
                  color="success"
                  size="small"
                  disabled={isResolved}
                  onClick={() => openResolveDialog(params.row)}
                >
                  <CheckCircleIcon />
                </IconButton>
              </span>
            </Tooltip>
            <Tooltip title="Удалить инцидент">
              <IconButton
                color="error"
                size="small"
                onClick={() => handleDelete(params.row)}
              >
                <DeleteIcon />
              </IconButton>
            </Tooltip>
          </Box>
        );
      },
    },
  ];

  return (
    <Box>
      <Box sx={{ mb: 4 }}>
        <Typography variant="h4" sx={{ mb: 0.5 }}>
          Инциденты
        </Typography>
        <Typography variant="body2" color="text.secondary">
          Журнал событий безопасности
        </Typography>
      </Box>

      <Box sx={{ display: 'flex', gap: 2, mb: 3, flexWrap: 'wrap' }}>
        <TextField
          placeholder="Поиск по описанию или станции..."
          size="small"
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPaginationModel((prev) => ({ ...prev, page: 0 }));
          }}
          sx={{ minWidth: 280 }}
        />
        <FormControl size="small" sx={{ minWidth: 130 }}>
          <InputLabel>Статус</InputLabel>
          <Select value={statusFilter} label="Статус" onChange={handleStatusChange}>
            <MenuItem value="all">Все</MenuItem>
            <MenuItem value="open">Открыты</MenuItem>
            <MenuItem value="resolved">Решены</MenuItem>
          </Select>
        </FormControl>
        <FormControl size="small" sx={{ minWidth: 140 }}>
          <InputLabel>Важность</InputLabel>
          <Select value={severityFilter} label="Важность" onChange={handleSeverityChange}>
            <MenuItem value="all">Все</MenuItem>
            <MenuItem value="critical">Критическая</MenuItem>
            <MenuItem value="high">Высокая</MenuItem>
            <MenuItem value="medium">Средняя</MenuItem>
            <MenuItem value="low">Низкая</MenuItem>
          </Select>
        </FormControl>
      </Box>

      <DataGrid
        rows={filteredRows}
        columns={columns}
        loading={loading}
        paginationModel={paginationModel}
        onPaginationModelChange={setPaginationModel}
        pageSizeOptions={[5, 10, 25, 50]}
        sortModel={sortModel}
        onSortModelChange={setSortModel}
        disableRowSelectionOnClick
        density="comfortable"
        sx={{ border: 'none' }}
      />

      <Dialog open={resolveDialogOpen} onClose={closeResolveDialog} maxWidth="sm" fullWidth>
        <DialogTitle>Решение инцидента</DialogTitle>
        <DialogContent>
          <Typography variant="body2" color="text.secondary" gutterBottom>
            {selectedIncident?.description}
          </Typography>
          <TextField
            autoFocus
            margin="dense"
            label="Комментарий к решению"
            fullWidth
            multiline
            rows={3}
            value={resolveComment}
            onChange={(e) => setResolveComment(e.target.value)}
            placeholder="Введите комментарий о решении инцидента..."
          />
        </DialogContent>
        <DialogActions>
          <Button onClick={closeResolveDialog} disabled={resolving}>
            Отмена
          </Button>
          <Button
            onClick={handleResolve}
            variant="contained"
            color="success"
            disabled={resolving}
          >
            {resolving ? 'Решаем...' : 'Решить'}
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
