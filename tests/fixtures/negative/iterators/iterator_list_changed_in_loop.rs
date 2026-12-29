fn items(list: &Vec<i32>) -> impl Iterator<Item = i32> + '_ {
    list.iter().copied()
}

fn main() {
    let mut list = vec![1];
    for x in items(&list) {
        list.push(x);
    }
}
