fn Sum(rows: &Vec<Vec<i32>>) -> i32 {
    let mut sum = 0;
    for row in rows { for value in row { sum += value; } }
    sum
}
fn Triangle(size: i32) -> Vec<Vec<i32>> {
    let mut rows: Vec<Vec<i32>> = Vec::new();
    for i in 0..size as usize {
        let mut row = Vec::new();
        for k in 0..=i { row.push(if k == 0 || k == i { 1 } else { rows[i - 1][k - 1] + rows[i - 1][k] }); }
        rows.push(row);
    }
    rows
}
fn main() {
    let mut rows = Triangle(6);
    print!("{}\r\n", Sum(&rows));
    rows[1].push(100);
    rows[2][0] = 7;
    rows[3][1] += 4;
    print!("{}\r\n", Sum(&rows));
    for row in &mut rows { row.remove(0); }
    print!("{}\r\n", Sum(&rows));
    rows[0] = vec![1, 2, 3];
    rows.remove(4);
    rows.insert(1, vec![50]);
    rows.reverse();
    for row in &rows { print!("{}\r\n", row.len()); }
    rows.clear();
    rows.push(Vec::new());
    std::process::exit((rows.len() * 10 + rows[0].len()) as i32);
}
